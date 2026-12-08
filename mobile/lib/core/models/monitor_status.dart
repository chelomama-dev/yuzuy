/// Health of a monitor or of a single check.
enum MonitorStatus {
  up,
  degraded,
  down,
  paused,

  /// Not paused and never checked yet: neither up nor down until the first
  /// result lands (only for monitors, never for a single check).
  pending,

  /// A value this app version does not know about yet.
  unknown,
}
