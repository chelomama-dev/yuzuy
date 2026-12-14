import 'package:material_ui/material_ui.dart';
import 'package:yuzuy/app/theme.dart';
import 'package:yuzuy/core/models/monitor_status.dart';
import 'package:yuzuy/core/widgets/status_badge.dart';
import 'package:yuzuy/features/dashboard/data/team_health.dart';
import 'package:yuzuy/l10n/l10n.dart';

/// One-glance answer to "is everything all right?".
class HealthBanner extends StatelessWidget {
  const HealthBanner({required this.health, super.key});

  final TeamHealth health;

  String _headline(AppLocalizations l10n) => switch (health.overall) {
    MonitorStatus.down => l10n.healthDown(health.count(MonitorStatus.down)),
    MonitorStatus.degraded => l10n.healthDegraded(
      health.count(MonitorStatus.degraded),
    ),
    MonitorStatus.up => l10n.healthAllUp,
    MonitorStatus.paused => l10n.healthAllPaused,
    MonitorStatus.pending => l10n.waitingFirstCheck,
    MonitorStatus.unknown => l10n.healthUnknown,
  };

  /// The counts that the headline does not already say.
  String _details(AppLocalizations l10n) {
    final overall = health.overall;
    final headlineHasCount =
        overall == MonitorStatus.down || overall == MonitorStatus.degraded;
    String? part(MonitorStatus status, String Function(int) label) {
      final count = health.count(status);
      if (count == 0 || (headlineHasCount && status == overall)) return null;
      return label(count);
    }

    return [
      ?part(MonitorStatus.up, l10n.healthCountUp),
      ?part(MonitorStatus.degraded, l10n.healthCountDegraded),
      ?part(MonitorStatus.paused, l10n.healthCountPaused),
      ?part(MonitorStatus.pending, l10n.healthCountPending),
      ?part(MonitorStatus.unknown, l10n.healthCountUnknown),
    ].join(' · ');
  }

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    final colors = StatusColors.from(context);
    final tone = colors.of(health.overall);
    final details = _details(context.l10n);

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
                        _headline(context.l10n),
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
