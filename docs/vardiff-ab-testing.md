# Runtime VarDiff A/B profiles

Miningcore exposes two runtime sampling profiles per pool and Stratum port:

- **Baseline** is the pool-wide default profile. It uses 30 shares with a 10-share half-life.
- **Candidate** is the experiment profile and also defaults to 30 shares with a 10-share half-life. Change Candidate and assign selected workers only when running an A/B experiment.

The 30/10 sampling estimator is shared by all VarDiff-enabled ports. Per-port retarget timing,
variance and adjustment caps remain separate configuration. See the
[VarDiff guide](variable-difficulty.md) for the current Bitcoin and non-Bitcoin settings.

The profile manager is consulted for every share and idle retarget, so changing profiles or moving a worker between arms affects an already connected worker on its next vardiff calculation. Difficulty still changes only when Miningcore's normal retarget timing and range rules permit it. Worker assignment keys are the exact miner address and worker name, scoped to pool and port. Unassigned workers use Baseline.

The Admin API requires the configured admin bearer token. Read the current state with:

```http
GET /api/admin/pools/{poolId}/ports/{port}/vardiff-ab
```

Update both arms (half-life is measured in shares; zero means uniform weighting):

```http
PUT /api/admin/pools/{poolId}/ports/{port}/vardiff-ab/profiles
Content-Type: application/json

{
  "baseline": { "sampleCount": 30, "halfLifeShares": 10 },
  "candidate": { "sampleCount": 40, "halfLifeShares": 20 }
}
```

Assign or move a connected worker immediately:

```http
PUT /api/admin/pools/{poolId}/ports/{port}/vardiff-ab/assignments
Content-Type: application/json

{ "miner": "address", "worker": "worker-9", "profile": "Candidate" }
```

Use `Baseline` to move a worker back to control. Delete the assignment to use the current Baseline default again:

```http
DELETE /api/admin/pools/{poolId}/ports/{port}/vardiff-ab/assignments/{miner}/{worker}
```

Limits: sample count 2–256; half-life 0–1000 shares. Runtime settings are held in process memory and reset when Miningcore restarts. Persisting experiment definitions and assignments is a separate follow-up.
