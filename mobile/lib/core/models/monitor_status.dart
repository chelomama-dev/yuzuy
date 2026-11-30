/// Health of a monitor or of a single check.
enum MonitorStatus {
  up,
  degraded,
  down,
  paused,

  /// A value this app version does not know about yet.
  unknown,
}
