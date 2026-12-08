import 'package:material_ui/material_ui.dart';
import 'package:yuzuy/app/theme.dart';
import 'package:yuzuy/core/models/monitor_status.dart';
import 'package:yuzuy/core/widgets/status_badge.dart';
import 'package:yuzuy/features/dashboard/data/team_health.dart';

/// One-glance answer to "is everything all right?".
class HealthBanner extends StatelessWidget {
  const HealthBanner({required this.health, super.key});

  final TeamHealth health;

  String get _headline => switch (health.overall) {
    MonitorStatus.down => _plural(
      health.count(MonitorStatus.down),
      'monitor caído',
      'monitores caídos',
    ),
    MonitorStatus.degraded => _plural(
      health.count(MonitorStatus.degraded),
      'monitor degradado',
      'monitores degradados',
    ),
    MonitorStatus.up => 'Todo operativo',
    MonitorStatus.paused => 'Todo en pausa',
    MonitorStatus.pending => 'Esperando la primera comprobación',
    MonitorStatus.unknown => 'Estado desconocido',
  };

  /// The counts that the headline does not already say.
  String get _details {
    final overall = health.overall;
    final headlineHasCount =
        overall == MonitorStatus.down || overall == MonitorStatus.degraded;
    String? part(MonitorStatus status, String one, String many) {
      final count = health.count(status);
      if (count == 0 || (headlineHasCount && status == overall)) return null;
      return _plural(count, one, many);
    }

    return [
      ?part(MonitorStatus.up, 'operativo', 'operativos'),
      ?part(MonitorStatus.degraded, 'degradado', 'degradados'),
      ?part(MonitorStatus.paused, 'en pausa', 'en pausa'),
      ?part(MonitorStatus.pending, 'pendiente', 'pendientes'),
      ?part(MonitorStatus.unknown, 'sin datos', 'sin datos'),
    ].join(' · ');
  }

  static String _plural(int count, String one, String many) =>
      '$count ${count == 1 ? one : many}';

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    final colors = StatusColors.from(context);
    final tone = colors.of(health.overall);
    final details = _details;

    return DecoratedBox(
      decoration: BoxDecoration(
        color: tone.container,
        borderRadius: BorderRadius.circular(12),
      ),
      child: Padding(
        padding: const EdgeInsets.all(16),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            Row(
              children: [
                Icon(statusIcon(health.overall), color: tone.onContainer),
                const SizedBox(width: 12),
                Expanded(
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      Text(
                        _headline,
                        style: theme.textTheme.titleLarge?.copyWith(
                          color: tone.onContainer,
                        ),
                      ),
                      if (details.isNotEmpty)
                        Text(
                          details,
                          style: theme.textTheme.bodyMedium?.copyWith(
                            color: tone.onContainer,
                          ),
                        ),
                    ],
                  ),
                ),
              ],
            ),
            const SizedBox(height: 12),
            // The share of each status across the team.
            ExcludeSemantics(
              child: ClipRRect(
                borderRadius: BorderRadius.circular(3),
                child: SizedBox(
                  height: 6,
                  child: Row(
                    crossAxisAlignment: CrossAxisAlignment.stretch,
                    children: [
                      for (final status in const [
                        MonitorStatus.down,
                        MonitorStatus.degraded,
                        MonitorStatus.up,
                        MonitorStatus.pending,
                        MonitorStatus.paused,
                        MonitorStatus.unknown,
                      ])
                        if (health.count(status) > 0)
                          Expanded(
                            flex: health.count(status),
                            child: Padding(
                              padding: const EdgeInsets.only(right: 2),
                              child: ColoredBox(color: colors.of(status).solid),
                            ),
                          ),
                    ],
                  ),
                ),
              ),
            ),
          ],
        ),
      ),
    );
  }
}
