# CoiledCoin II AuxPoW

CoiledCoin II (CLC2) is a SHA-256d auxiliary chain with AuxPoW chain ID 16. It
uses createauxblock(address) and submitauxblock(hash, proof).

The Bitcoin merged-mining pool supports five auxiliary children. When CLC2 is
enabled, it builds a 32-slot chain-merkle tree (height 5), includes all five
children in the coinbase commitment, validates CLC2 payout addresses, records
CLC2 shares, and submits CLC2 candidates independently.

The five-child configuration fields are:

    "quinaryAuxPoolId": "coiledcoin2-auxiliary-pplns",
    "quinaryAddressParameter": "clc2",
    "quinaryAuxiliarySymbol": "CLC2",
    "quinaryAuxiliaryChainId": 16,
    "quinaryLegacyGetAuxBlock": false

Create the CLC2 pool wallet before enabling the child pool. Keep its RPC
credentials private and expose RPC only on MiningCore's dedicated internal
Docker network. Mining workers can provide clc2=<address> in their Stratum
password; when requireAuxAddress is false, missing values are credited to the
configured CLC2 pool wallet.

This deployment's published CI image is built from the
feature/clc2-quinary-auxpow branch. Its immutable tag is
ghcr.io/arqop/miningcore:clc2-quinary-<commit-sha>; the CI workflow also
updates ghcr.io/arqop/miningcore:clc2-quinary for the branch's latest commit.
