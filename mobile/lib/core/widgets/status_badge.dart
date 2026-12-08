import 'package:material_ui/material_ui.dart';
import 'package:yuzuy/app/theme.dart';
import 'package:yuzuy/core/models/monitor_status.dart';

String statusLabel(MonitorStatus status) => switch (status) {
  MonitorStatus.up => 'Operativo',
  MonitorStatus.degraded => 'Degradado',
  MonitorStatus.down => 'Caído',
  MonitorStatus.paused => 'En pausa',
  MonitorStatus.pending => 'Pendiente',
  MonitorStatus.unknown => 'Sin datos',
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
              statusLabel(status),
              style: Theme.of(context).textTheme.labelMedium
                  ?.copyWith(color: tone.onContainer),
            ),
          ],
        ),
      ),
    );
  }
}
