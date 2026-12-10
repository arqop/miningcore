# Zetacoin and Mydogecoin AuxPoW

Mydogecoin can be merged-mined by the existing Zetacoin Scrypt pool. Miners connect to the
Zetacoin Stratum port; Miningcore adds the Mydogecoin AuxPoW commitment to Zetacoin jobs and submits
valid child candidates with Mydogecoin's `submitauxblock` RPC. Mydogecoin has chain ID 417 and
30-block coinbase maturity on mainnet.

The Mydogecoin pool entry is auxiliary-only: keep it enabled for accounting and template creation,
set `auxiliaryOnly` to `true`, set `enableInternalStratum` to `false`, and omit `ports`. It appears in
the pool list and has no separate miner endpoint. Configure the existing Zetacoin pool with:

```json
"mergedMining": {
  "enabled": true,
  "auxPoolId": "mydogecoin-auxiliary-pplns",
  "addressParameter": "mydoge",
  "auxiliarySymbol": "MYDOGE",
  "auxiliaryChainId": 417,
  "legacyGetAuxBlock": false,
  "requireAuxAddress": false
}
```

The child pool uses PPLNS with payment processing enabled and a pool-owned Mydogecoin wallet. A
miner can opt into personal Mydogecoin payouts by adding `mydoge=<address>` to the Stratum password,
for example `mydoge=YOUR_MYDOGE_ADDRESS`. If the parameter is absent, the miner still contributes
to the Mydogecoin child work and the pool wallet receives the credited shares and any block reward.
Invalid supplied addresses are rejected. Keep the normal 1% pool fee.

The daemon must be synchronized and wallet-enabled for PPLNS payments. Miningcore reaches RPC only
on the private Zetacoin RPC backend network; expose the Mydogecoin P2P port for peer discovery, but
do not publish its RPC port. `createauxblock` templates are polled independently of Zetacoin tip
updates, so the child should be listed in pool statistics while miners continue using only the
Zetacoin port.
