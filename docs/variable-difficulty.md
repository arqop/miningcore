# Variable difficulty (VarDiff)

Variable difficulty (VarDiff) changes a worker's share target so the pool receives shares at a
useful rate. It changes the difficulty of submitted shares, not the miner's hashrate or coin
network difficulty. A worker with slow shares is assigned lower difficulty; a worker with fast
shares is assigned higher difficulty.

## Rolling share estimator

Each VarDiff-enabled pool port uses the pool-wide Baseline profile by default. The production
default keeps up to the latest **30 accepted-share intervals** for each connection. Newer samples
have more weight: an older sample's weight is halved for every **10 newer shares**. This is an
exponential age weighting measured in shares, not wall-clock time.

The estimator retains its rolling history after a difficulty retarget. Because each sample records
the difficulty at which it was found, Miningcore normalizes mixed-difficulty history to the
worker's current difficulty before calculating the interval. A retarget therefore does not throw
away the preceding observations. The history starts fresh on a new connection, a profile change,
or invalid timing data.

The reconnect cache can restore a worker's last difficulty as a starting point, but it does not
restore the old estimator samples. A reconnect always starts a fresh sampling window.

## Bitcoin merged pool settings

The Bitcoin merged-mining endpoint on port 3333 currently uses:

| Setting | Value | Effect |
| --- | ---: | --- |
| Target share interval | 15 seconds | About four accepted shares per minute per worker, on average |
| Retarget check interval | 60 seconds | A worker is not retargeted more often than once per minute |
| Variance band | 40% | No retarget while the estimated interval remains about 9–21 seconds |
| Retarget fraction | 0.25 | Move partway toward the calculated difficulty to smooth changes |
| Maximum delta | 25% | Cap one retarget to at most 25% above or below the current difficulty |
| Minimum difficulty | 0.000001 | Lowest automatic share difficulty |

The retarget fraction smooths the calculated adjustment first; the 25% delta is an outer cap.
Actual changes can be much smaller than 25%. The estimator updates from accepted shares, and the
pool's normal retarget timing and difficulty bounds still apply.

## Runtime profiles

The Baseline and Candidate sampling profiles are configurable through the authenticated Admin
API. Both default to the production 30-share/10-share-half-life estimator. Unassigned workers use
Baseline. For an A/B test, change Candidate and assign selected workers by exact miner address and
worker name. Profile edits are checked on each share and idle retarget, so they can affect an
already-connected worker without a reconnect; changing profiles resets that connection's sampling
history.

See [Runtime VarDiff A/B profiles](vardiff-ab-testing.md) for the Admin API requests and limits.
Runtime profile edits and worker assignments are in memory and return to their defaults when
Miningcore restarts.
