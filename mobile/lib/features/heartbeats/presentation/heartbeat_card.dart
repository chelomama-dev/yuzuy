import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:material_ui/material_ui.dart';
import 'package:yuzuy/core/providers.dart';
import 'package:yuzuy/core/utils/formatters.dart';
import 'package:yuzuy/core/widgets/status_badge.dart';
import 'package:yuzuy/features/heartbeats/data/heartbeat_models.dart';
import 'package:yuzuy/l10n/l10n.dart';

class HeartbeatCard extends ConsumerWidget {
  const HeartbeatCard({
    required this.heartbeat,
    required this.onTap,
    super.key,
  });

  final HeartbeatSummary heartbeat;
  final VoidCallback onTap;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final theme = Theme.of(context);
    final l10n = context.l10n;
    final muted = theme.colorScheme.onSurfaceVariant;
    final lastPing = heartbeat.lastPingAt;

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
                      heartbeat.name,
                      maxLines: 2,
                      overflow: TextOverflow.ellipsis,
                      style: theme.textTheme.titleMedium,
                    ),
                  ),
                  const SizedBox(width: 8),
                  StatusBadge(heartbeat.status),
                ],
              ),
              const SizedBox(height: 4),
              Text(
                l10n.heartbeatEvery(formatSeconds(heartbeat.periodSeconds)),
                style: theme.textTheme.bodySmall?.copyWith(color: muted),
              ),
              const SizedBox(height: 4),
              Text(
                lastPing == null
                    ? l10n.heartbeatNoPings
                    : l10n.heartbeatLastPing(
                        formatRelative(
                          l10n,
                          lastPing,
                          ref.watch(clockProvider)(),
                        ),
                      ),
                style: theme.textTheme.bodyMedium,
              ),
            ],
          ),
        ),
      ),
    );
  }
}
