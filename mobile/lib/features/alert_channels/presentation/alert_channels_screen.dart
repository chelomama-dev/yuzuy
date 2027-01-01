import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';
import 'package:yuzuy/core/routing/routes.dart';
import 'package:yuzuy/core/utils/formatters.dart';
import 'package:yuzuy/core/widgets/state_views.dart';
import 'package:yuzuy/features/alert_channels/data/alert_channel_models.dart';
import 'package:yuzuy/features/alert_channels/presentation/alert_channel_labels.dart';
import 'package:yuzuy/features/alert_channels/presentation/alert_channels_providers.dart';
import 'package:yuzuy/features/teams/data/team_models.dart';
import 'package:yuzuy/features/teams/presentation/teams_providers.dart';
import 'package:yuzuy/l10n/l10n.dart';

/// The Discord, Slack and webhook channels that get a team's alerts.
class AlertChannelsScreen extends ConsumerWidget {
  const AlertChannelsScreen({required this.teamId, super.key});

  final String teamId;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final l10n = context.l10n;
    final provider = alertChannelsProvider(teamId);
    final team = ref
        .watch(meProvider)
        .value
        ?.teams
        .where((t) => t.teamId == teamId)
        .firstOrNull;
    final isAdmin = team?.role == TeamRole.admin;

    return Scaffold(
      appBar: AppBar(title: Text(l10n.alertChannels)),
      floatingActionButton: isAdmin
          ? FloatingActionButton.extended(
              onPressed: () => context.push(Routes.newAlertChannel(teamId)),
              icon: const Icon(Icons.add),
              label: Text(l10n.addChannel),
            )
          : null,
      body: SafeArea(
        child: AsyncView(
          value: ref.watch(provider),
          onRetry: () => ref.invalidate(provider),
          builder: (channels) => RefreshIndicator(
            onRefresh: () async {
              ref.invalidate(provider);
              try {
                await ref.read(provider.future);
              } on Object {
                // Shown by AsyncView.
              }
            },
            child: ListView(
              physics: const AlwaysScrollableScrollPhysics(),
              padding: const EdgeInsets.fromLTRB(16, 8, 16, 96),
              children: [
                Text(l10n.alertChannelsIntro),
                if (team != null && !isAdmin) ...[
                  const SizedBox(height: 8),
                  Text(l10n.alertChannelsAdminsOnly),
                ],
                const SizedBox(height: 16),
                if (channels.isEmpty)
                  Text(l10n.noAlertChannels)
                else
                  for (final channel in channels)
                    _ChannelCard(
                      key: ValueKey(channel.channelId),
                      teamId: teamId,
                      channel: channel,
                      isAdmin: isAdmin,
                    ),
              ],
            ),
          ),
        ),
      ),
    );
  }
}

class _ChannelCard extends ConsumerStatefulWidget {
  const _ChannelCard({
    required this.teamId,
    required this.channel,
    required this.isAdmin,
    super.key,
  });

  final String teamId;
  final AlertChannel channel;
  final bool isAdmin;

  @override
  ConsumerState<_ChannelCard> createState() => _ChannelCardState();
}

class _ChannelCardState extends ConsumerState<_ChannelCard> {
  var _busy = false;

  Future<void> _run(Future<void> Function(AlertChannelActions) action) async {
    setState(() => _busy = true);
    try {
      await action(ref.read(alertChannelActionsProvider));
    } on Object catch (error) {
      if (mounted) showMessage(context, errorMessage(context.l10n, error));
    }
    if (mounted) setState(() => _busy = false);
  }

  Future<void> _test() => _run((actions) async {
    final channel = widget.channel;
    final result = await actions.test(widget.teamId, channel.channelId);
    if (!mounted) return;
    final l10n = context.l10n;
    showMessage(
      context,
      result.delivered
          ? l10n.channelTestDelivered(channel.name)
          : l10n.channelTestFailed(
              channel.name,
              channelErrorLabel(l10n, result.error),
            ),
    );
  });

  Future<void> _delete() async {
    final channel = widget.channel;
    final confirmed = await showDialog<bool>(
      context: context,
      builder: (context) => AlertDialog(
        title: Text(context.l10n.deleteNamedTitle(channel.name)),
        content: Text(context.l10n.deleteChannelBody),
        actions: [
          TextButton(
            onPressed: () => Navigator.of(context).pop(false),
            child: Text(context.l10n.cancel),
          ),
          TextButton(
            style: TextButton.styleFrom(
              foregroundColor: Theme.of(context).colorScheme.error,
            ),
            onPressed: () => Navigator.of(context).pop(true),
            child: Text(context.l10n.delete),
          ),
        ],
      ),
    );
    if (confirmed != true || !mounted) return;
    await _run((actions) => actions.delete(widget.teamId, channel.channelId));
  }

  @override
  Widget build(BuildContext context) {
    final l10n = context.l10n;
    final theme = Theme.of(context);
    final channel = widget.channel;
    final muted = theme.textTheme.bodySmall?.copyWith(
      color: theme.colorScheme.onSurfaceVariant,
    );
    final lastSentAt = channel.lastSentAt;

    return Padding(
      padding: const EdgeInsets.only(bottom: 8),
      child: Card(
        key: Key('channel-${channel.name}'),
        child: Padding(
          padding: const EdgeInsets.fromLTRB(16, 12, 12, 8),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            spacing: 4,
            children: [
              Text(channel.name, style: theme.textTheme.titleMedium),
              // Discord and Slack already say where the alerts go.
              Text(
                channel.kind == AlertChannelKind.webhook
                    ? '${channelKindLabel(channel.kind)} · ${channel.host}'
                    : channelKindLabel(channel.kind),
                style: muted,
              ),
              Text(
                lastSentAt == null
                    ? l10n.channelNeverSent
                    : l10n.channelLastSent(formatDateTime(l10n, lastSentAt)),
                style: muted,
              ),
              if (channel.lastError case final error?)
                Text(
                  channel.isDisabled
                      ? l10n.channelDisabled(channelErrorLabel(l10n, error))
                      : l10n.channelLastError(channelErrorLabel(l10n, error)),
                  style: theme.textTheme.bodySmall?.copyWith(
                    color: theme.colorScheme.error,
                  ),
                ),
              if (widget.isAdmin)
                Align(
                  alignment: Alignment.centerRight,
                  child: Wrap(
                    spacing: 8,
                    children: [
                      TextButton(
                        onPressed: _busy ? null : _delete,
                        child: Text(l10n.delete),
                      ),
                      FilledButton.tonal(
                        onPressed: _busy ? null : _test,
                        child: Text(l10n.sendTest),
                      ),
                    ],
                  ),
                ),
            ],
          ),
        ),
      ),
    );
  }
}
