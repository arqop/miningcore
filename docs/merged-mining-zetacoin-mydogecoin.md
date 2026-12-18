# Zetacoin Scrypt AuxPoW status

**Status (2026-12-18): paused.** Zetacoin remains the standalone Scrypt pool
parent on TCP 8890. MYDOGE and Worldcoin are disconnected from Zetacoin AuxPoW,
and their auxiliary pool entries are disabled. Their daemons and wallets remain
available for future compatibility work.

The live audit found that Zetacoin's timestamped parent coinbase serialization
does not match the standard transaction AuxPoW parsing expected by these child
implementations. MYDOGE candidate submission logged
`ReadCompactSize(): size too large`; source review found the same parsing
incompatibility in Worldcoin, though no Worldcoin candidate reached submission.
This is a format incompatibility, not evidence that either child chain or wallet
is unavailable.

After removing Zetacoin's `mergedMining` configuration and disabling both
child entries, MiningCore restarted successfully. Zetacoin workers reconnected
and accepted shares on TCP 8890. No Scrypt AuxPoW child work or child payouts
are being routed right now. Public reachability of TCP 8890 was not rechecked.

The SHA-256d Bitcoin parent setup is separate and remains active, including
CLC2. CLC2 blocks 34164, 34168, and 34264 were visible with AuxPoW proofs at
chain index 14 for chain ID 16.

Re-enable MYDOGE or Worldcoin only after selecting a compatible parent and
passing an end-to-end child block submission and acceptance check. The current
configuration is recorded in `config.template.json`; render a private runtime
config from that template and the host's private `.env`.

