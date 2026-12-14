import 'package:material_ui/material_ui.dart';
import 'package:yuzuy/app/theme.dart';
import 'package:yuzuy/core/models/monitor_status.dart';
import 'package:yuzuy/l10n/l10n.dart';

String statusLabel(AppLocalizations l10n, MonitorStatus status) =>
    switch (status) {
      MonitorStatus.up => l10n.statusUp,
      MonitorStatus.degraded => l10n.statusDegraded,
      MonitorStatus.down => l10n.statusDown,
      MonitorStatus.paused => l10n.statusPaused,
      MonitorStatus.pending => l10n.statusPending,
      MonitorStatus.unknown => l10n.statusUnknown,
    };

/// Each status has its own shape, so color is never the only cue.
IconData statusIcon(MonitorStatus status) => switch (status) {
  MonitorStatus.up => Icons.check_circle,
  MonitorStatus.degraded => Icons.warning_rounded,
  MonitorStatus.down => Icons.cancel,
  MonitorStatus.paused => Icons.pause_circle,
  MonitorStatus.pending => Icons.schedule,
  MonitorStatus.unknown => Icons.help,
};

class StatusBadge extends StatelessWidget {
  const StatusBadge(this.status, {super.key});

  final MonitorStatus status;

  @override
  Widget build(BuildContext context) {
    final tone = StatusColors.from(context).of(status);
    return DecoratedBox(
      decoration: ShapeDecoration(
        color: tone.container,
        shape: const StadiumBorder(),
      ),
      child: Padding(
        padding: const EdgeInsets.fromLTRB(8, 4, 10, 4),
        child: Row(
          mainAxisSize: MainAxisSize.min,
          children: [
            Icon(statusIcon(status), size: 16, color: tone.onContainer),
            const SizedBox(width: 4),
            Text(
              statusLabel(context.l10n, status),
              style: Theme.of(context).textTheme.labelMedium
                  ?.copyWith(color: tone.onContainer),
            ),
          ],
        ),
      ),
    );
  }
}
