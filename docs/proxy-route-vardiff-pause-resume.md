# Proxy route vardiff pause and resume

The ARQOP SHA256 proxy keeps one upstream Miningcore connection per worker and route. Only one route is active for a worker at a time. When the proxy changes routes, it sends `mining.pause` to the old upstream connection and `mining.resume` to the selected connection.

Miningcore retains each connection's assigned vardiff and estimator state while paused. Its idle vardiff sweep does not retarget a paused connection. On resume, the paused duration is removed from share and retarget timing, so time spent mining another route is not treated as miner inactivity on this route.

Shares already accepted while the pause request was in flight are retained and added to the route's estimator when it resumes. Their contribution is limited to the active interval leading up to the pause; time spent paused is excluded. This preserves accepted work without allowing inactive time to drive an idle difficulty change.

These methods are an internal proxy-to-Miningcore Stratum extension. Ordinary miners do not need to send them. Miningcore responds with a JSON-RPC `true` on success and rejects requests that arrive before worker authorization.
