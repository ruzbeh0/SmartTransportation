# Suite review repair: R06

Custom rule editing and deletion now dispose their EntityManager query instances on all exit paths. Deletion also scopes both temporary snapshots. Rule matching, built-in-rule protection, route effects and public bridge signatures are preserved.

All 33 route-policy regressions and the installed-game compatibility smoke pass. The shared `ReviewFixContracts` harness checks finally-based query disposal in both fresh compiled editor paths; its 14 shared checks also cover RWH and RJS.

Official isolated Release and Debug builds, UI builds and Windows/macOS/Linux platform output pass with one existing C# warning and zero errors (existing Sass deprecation notices remain). Publish XML and original local IL postprocessor PID are preserved. Nothing was installed/published and the game was not launched. Live editing, route behavior and memory profiling remain runtime checks. Evidence: `.tmp/suite-fixes-20261126/smart` in the parent Repos workspace.
