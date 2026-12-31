import 'package:material_ui/material_ui.dart';
import 'package:yuzuy/app/theme.dart';
import 'package:yuzuy/core/utils/formatters.dart';
import 'package:yuzuy/core/widgets/status_badge.dart';
import 'package:yuzuy/features/monitors/data/monitor_models.dart';
import 'package:yuzuy/l10n/l10n.dart';

class MonitorCard extends StatelessWidget {
  const MonitorCard({required this.monitor, required this.onTap, super.key});

  final MonitorSummary monitor;
  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    final muted = theme.colorScheme.onSurfaceVariant;
    final sslDays = monitor.sslDaysRemaining;

    return Card(
      child: InkWell(
        onTap: onTap,
        child: Padding(
          padding: const EdgeInsets.fromLTRB(16, 12, 12, 12),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Row(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Expanded(
                    child: Text(
                      monitor.name,
                      maxLines: 2,
                      overflow: TextOverflow.ellipsis,
                      style: theme.textTheme.titleMedium,
                    ),
                  ),
                  const SizedBox(width: 8),
                  StatusBadge(monitor.status),
                ],
              ),
              const SizedBox(height: 4),
              Text(
                '${monitor.httpMethod} '
                '${monitor.url.replaceFirst(RegExp('^https?://'), '')}',
                maxLines: 1,
                overflow: TextOverflow.ellipsis,
                style: AppTheme.mono(theme.textTheme.bodySmall)
                    .copyWith(color: muted),
              ),
              if (monitor.isBlockedInSpain) ...[
                const SizedBox(height: 6),
                Text(
                  context.l10n.blockedInSpain,
                  style: theme.textTheme.labelMedium?.copyWith(
                    color: StatusColors.from(context).degraded.text,
                  ),
                ),
              ],
              const SizedBox(height: 10),
              Wrap(
                spacing: 24,
                runSpacing: 8,
                crossAxisAlignment: WrapCrossAlignment.end,
                children: [
                  _Metric(
                    label: context.l10n.uptime24h,
                    value: formatPercent(
                      context.l10n,
                      monitor.uptime24hPercent,
                    ),
                  ),
                  _Metric(
                    label: context.l10n.latency,
                    value: formatMs(monitor.lastTotalMs),
                  ),
                  if (sslDays != null) SslBadge(days: sslDays),
                ],
              ),
            ],
          ),
        ),
      ),
    );
  }
}

class _Metric extends StatelessWidget {
  const _Metric({required this.label, required this.value});

  final String label;
  final String value;

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    return MergeSemantics(
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Text(
            label,
            style: theme.textTheme.labelSmall?.copyWith(
              color: theme.colorScheme.onSurfaceVariant,
            ),
          ),
          Text(
            value,
            style: theme.textTheme.titleSmall?.copyWith(
              fontFeatures: const [FontFeature.tabularFigures()],
            ),
          ),
        ],
      ),
    );
  }
}

/// Days left on the certificate, colored once it needs attention.
class SslBadge extends StatelessWidget {
  const SslBadge({required this.days, super.key});

  final int days;

  @override
  Widget build(BuildContext context) {
    final colors = StatusColors.from(context);
    final theme = Theme.of(context);
    final tone = days <= 7
        ? colors.down
        : days <= 14
        ? colors.degraded
        : null;

    return DecoratedBox(
      decoration: BoxDecoration(
        color: tone?.container,
        borderRadius: BorderRadius.circular(6),
        border: tone == null
            ? Border.all(color: theme.colorScheme.outlineVariant)
            : null,
      ),
      child: Padding(
        padding: const EdgeInsets.symmetric(horizontal: 8, vertical: 3),
        child: Text(
          'SSL $days d',
          semanticsLabel: context.l10n.sslExpiresInDays(days),
          style: theme.textTheme.labelMedium?.copyWith(
            color: tone?.onContainer ?? theme.colorScheme.onSurfaceVariant,
          ),
        ),
      ),
    );
  }
}
