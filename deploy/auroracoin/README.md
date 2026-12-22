# ARQOP Mining Pool deployment

This directory contains the tracked deployment definition for the shared
MiningCore and PostgreSQL stack on Elias. The production image is pinned to
`ghcr.io/arqop/miningcore:clc2-quinary-b599369319402516ab27dc07b77aa84d7dfc87d9`.

## What is deployed

MiningCore loads its private runtime config from `config/config.json`. Generate
that file from the tracked `config.template.json` and a private `.env` file
with `render_config.py`. The template describes 13 pool entries: 10 enabled
entries and three disabled entries (standalone Terracoin, MYDOGE auxiliary,
and Worldcoin auxiliary). The live Scrypt route is Zetacoin on TCP 8890;
MYDOGE and Worldcoin AuxPoW are paused. Bitcoin's SHA-256d parent serves TCP
3333 and currently carries five AuxPoW children, including CLC2. Auxiliary
entries have no separate Stratum ports. `coin-overrides.json` is tracked
separately because it contains public coin metadata, not credentials.

Compose publishes TCP 8875, 8876, 3333, 8890, 8891, and 5555. The edge
firewall/router determines which are public. Bullion256 uses 5555. The config
also contains Terracoin listeners 8877/8878, but Compose does not publish
those ports. The UI is served by the separately maintained
`arqop/Miningcore.WebUI` checkout selected by `POOL_UI_SOURCE`; the copied
`web/` folder is historical and is not used.

## Prepare secrets and config

On Elias, copy `.env.example` to `.env`. Fill every `CHANGE_ME` with the
existing daemon RPC credentials and intended pool wallet addresses. Use a
separate random `POSTGRES_PASSWORD` for the database bootstrap account and
`MININGCORE_DB_PASSWORD` for MiningCore's `pool_runtime` login. Set
`POOL_UI_SOURCE` to the clean checkout of `arqop/Miningcore.WebUI`.

Do not share `.env` contents or commit `.env` or the generated
`config/config.json`. Protect the file and render the full 13-pool config:

    chmod 600 .env
    python3 render_config.py
    docker compose config --quiet

The renderer reads values as data, without evaluating shell code. It refuses
missing or placeholder values, writes the generated config as root:10001 with
mode 0640, and never restarts the pool. Review the rendered config before
applying it with `docker compose up -d`.

## First-time database initialization

These steps are only for a genuinely new database volume. Do not rerun them on
the live pool or against an initialized database.

    docker compose up -d postgres
    docker exec -it arqop-pool-postgres-1 psql -U miningcore -d miningcore

Create the runtime role in psql, using `MININGCORE_DB_PASSWORD` from `.env`:

    CREATE ROLE pool_runtime LOGIN PASSWORD 'PASTE_MININGCORE_DB_PASSWORD_HERE';
    ALTER DATABASE miningcore OWNER TO pool_runtime;
    GRANT ALL ON SCHEMA public TO pool_runtime;

Import the schema with the runtime role as its owner:

    sed '1s/SET ROLE miningcore;/SET ROLE pool_runtime;/' ../../src/Miningcore/Persistence/Postgres/Scripts/createdb.sql \
      | docker exec -i arqop-pool-postgres-1 psql -X -U miningcore -d miningcore \
          -v ON_ERROR_STOP=1 --single-transaction -f -

For a new database only, apply the wallet payout control migration in the same
psql session without copying SQL files into a container:

    {
      printf '%s\n' "SELECT set_config('miningcore.wallet_control_app_role', :'app_role', false);"
      cat ../../src/Miningcore/Persistence/Postgres/Scripts/add_wallet_payout_control.sql
    } | docker exec -i arqop-pool-postgres-1 psql -X -U miningcore -d miningcore \
          -v app_role=pool_runtime -v ON_ERROR_STOP=1

The payout control migration intentionally starts paused.

## Start and inspect

From this directory, after reviewing the rendered config:

    docker compose pull miningcore
    docker compose up -d
    docker compose ps
    docker compose logs --tail=100 miningcore postgres

PostgreSQL uses an internal Docker network. Daemon RPC ports and PostgreSQL
port 5432 are not published. The UI container is reachable through the
`arqop-pool-web` alias at http://10.240.44.3:1880; admin and metrics routes
are denied by nginx. Direct Stratum reachability depends on host and edge
firewall rules as well as the published ports above.

## Persistence and backup

PostgreSQL data and MiningCore recovery/log state use named Docker volumes.
Back up the database and each wallet independently. A database dump can be
written to a protected location:

    umask 077
    docker compose exec -T postgres pg_dump -U miningcore miningcore > miningcore.sql

`docker compose down` keeps the volumes. Do not use `docker compose down -v`
unless you intend to delete pool accounting and recovery state.

## Litecoin and Mydogecoin merged mining

The Scrypt parent pool is `litecoin-mydogecoin-merged-pplns` on Stratum port `8892`.
Litecoin Core is reached on the private `litecoin-rpc` network. MYDOGE is the first AuxPoW child;
its auxiliary-only pool stays enabled for accounting, and miners may supply a `mydoge` payout
address parameter. When they omit it, rewards use the configured MYDOGE pool address.
The pool uses the existing 15-second Scrypt vardiff target. Keep the parent disabled until Litecoin
Core has completed its initial sync.
