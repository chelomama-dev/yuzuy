import 'dart:async';

import 'package:flutter/services.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';
import 'package:yuzuy/app/theme.dart';
import 'package:yuzuy/core/models/monitor_status.dart';
import 'package:yuzuy/core/providers.dart';
import 'package:yuzuy/core/routing/routes.dart';
import 'package:yuzuy/core/utils/formatters.dart';
import 'package:yuzuy/core/widgets/state_views.dart';
import 'package:yuzuy/core/widgets/status_badge.dart';
import 'package:yuzuy/features/heartbeats/data/heartbeat_models.dart';
import 'package:yuzuy/features/heartbeats/presentation/heartbeats_providers.dart';
import 'package:yuzuy/features/heartbeats/presentation/ping_command.dart';
import 'package:yuzuy/features/monitors/presentation/monitors_providers.dart';
import 'package:yuzuy/l10n/l10n.dart';

class HeartbeatDetailScreen extends ConsumerStatefulWidget {
  const HeartbeatDetailScreen({
    required this.teamId,
    required this.monitorId,
    super.key,
  });

  final String teamId;
  final String monitorId;

  @override
  ConsumerState<HeartbeatDetailScreen> createState() =>
      _HeartbeatDetailScreenState();
}

class _HeartbeatDetailScreenState extends ConsumerState<HeartbeatDetailScreen> {
  var _toggling = false;
  var _rotating = false;
  var _deleting = false;

  /// Someone setting up a job has this screen open to see its first ping
  /// arrive: look for it, for a while.
  static const _pendingPollInterval = Duration(seconds: 10);
  static const _pendingPollLimit = Duration(minutes: 10);
  late final DateTime _openedAt = ref.read(clockProvider)();
  Timer? _pendingPoll;

  MonitorKey get _key => (teamId: widget.teamId, monitorId: widget.monitorId);

  HeartbeatActions get _actions => ref.read(heartbeatActionsProvider);

  @override
  void initState() {
    super.initState();
    ref.listenManual(
      heartbeatDetailProvider(_key),
      _onHeartbeat,
      fireImmediately: true,
    );
  }

  @override
  void dispose() {
    _pendingPoll?.cancel();
    super.dispose();
  }

  void _onHeartbeat(
    AsyncValue<HeartbeatDetail>? previous,
    AsyncValue<HeartbeatDetail> next,
  ) {
    final heartbeat = next.value;
    if (heartbeat == null) return;
    final before = previous?.value;
    if (before != null &&
        (before.lastPingAt != heartbeat.lastPingAt ||
            before.status != heartbeat.status)) {
      ref
        ..invalidate(heartbeatEventsProvider(_key))
        ..invalidate(heartbeatsProvider(widget.teamId));
    }

    _pendingPoll?.cancel();
    final waited = ref.read(clockProvider)().difference(_openedAt);
    if (heartbeat.status == MonitorStatus.pending &&
        waited < _pendingPollLimit) {
      _pendingPoll = Timer(_pendingPollInterval, () {
        if (mounted) ref.invalidate(heartbeatDetailProvider(_key));
      });
    }
  }

  Future<bool> _confirm({
    required String title,
    required String body,
    required String action,
  }) async =>
      await showDialog<bool>(
        context: context,
        builder: (context) => AlertDialog(
          title: Text(title),
          content: Text(body),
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
              child: Text(action),
            ),
          ],
        ),
      ) ??
      false;

  Future<void> _setActive(bool active) async {
    setState(() => _toggling = true);
    try {
      await _actions.setPaused(_key, isPaused: !active);
    } on Object catch (error) {
      if (mounted) showMessage(context, errorMessage(context.l10n, error));
    }
    if (mounted) setState(() => _toggling = false);
  }

  Future<void> _rotate() async {
    final confirmed = await _confirm(
      title: context.l10n.rotatePingUrlTitle,
      body: context.l10n.rotatePingUrlBody,
      action: context.l10n.rotatePingUrl,
    );
    if (!confirmed || !mounted) return;
    setState(() => _rotating = true);
    try {
      await _actions.rotateToken(_key);
    } on Object catch (error) {
      if (mounted) showMessage(context, errorMessage(context.l10n, error));
    }
    if (mounted) setState(() => _rotating = false);
  }

  Future<void> _delete(HeartbeatDetail heartbeat) async {
    final confirmed = await _confirm(
      title: context.l10n.deleteNamedTitle(heartbeat.name),
      body: context.l10n.deleteHeartbeatBody,
      action: context.l10n.delete,
    );
    if (!confirmed || !mounted) return;
    setState(() => _deleting = true);
    try {
      await _actions.delete(_key);
      if (mounted) context.go(Routes.dashboard);
    } on Object catch (error) {
      if (!mounted) return;
      setState(() => _deleting = false);
      showMessage(context, errorMessage(context.l10n, error));
    }
  }

  Future<void> _refresh() async {
    ref
      ..invalidate(heartbeatDetailProvider(_key))
      ..invalidate(heartbeatEventsProvider(_key));
    try {
      await ref.read(heartbeatDetailProvider(_key).future);
    } on Object {
      // The view shows the failure.
    }
  }

  @override
  Widget build(BuildContext context) {
    final l10n = context.l10n;
    final heartbeat = ref.watch(heartbeatDetailProvider(_key));
    final value = heartbeat.value;

    return Scaffold(
      appBar: AppBar(
        title: Text(value?.name ?? l10n.heartbeat),
        actions: value == null
            ? null
            : [
                IconButton(
                  tooltip: l10n.edit,
                  onPressed: () => context.push(
                    Routes.editHeartbeat(widget.teamId, widget.monitorId),
                  ),
                  icon: const Icon(Icons.edit),
                ),
                PopupMenuButton<void>(
                  tooltip: l10n.moreOptions,
                  enabled: !_deleting && !_rotating,
                  itemBuilder: (context) => [
                    PopupMenuItem(
                      onTap: _rotate,
                      child: Text(l10n.rotatePingUrl),
                    ),
                    PopupMenuItem(
                      onTap: () => _delete(value),
                      child: Text(l10n.deleteHeartbeat),
                    ),
                  ],
                ),
              ],
      ),
      body: SafeArea(
        child: AsyncView(
          value: heartbeat,
          onRetry: () => ref.invalidate(heartbeatDetailProvider(_key)),
          builder: (data) => RefreshIndicator(
            onRefresh: _refresh,
            child: SingleChildScrollView(
              physics: const AlwaysScrollableScrollPhysics(),
              padding: const EdgeInsets.fromLTRB(16, 8, 16, 32),
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.stretch,
                children: [
                  _Header(heartbeat: data),
                  const SizedBox(height: 8),
                  SwitchListTile(
                    contentPadding: EdgeInsets.zero,
                    title: Text(l10n.monitoringActive),
                    value: !data.isPaused,
                    onChanged: _toggling ? null : _setActive,
                  ),
                  TextButton.icon(
                    onPressed: () => context.push(
                      Routes.incidents(
                        widget.teamId,
                        monitorId: widget.monitorId,
                      ),
                    ),
                    icon: const Icon(Icons.notifications_active_outlined),
                    label: Text(l10n.heartbeatIncidents),
                  ),
                  SectionTitle(l10n.connectJob),
                  _Setup(pingPath: data.pingPath),
                  SectionTitle(l10n.recentHistory),
                  _Events(heartbeatKey: _key),
                ],
              ),
            ),
          ),
        ),
      ),
    );
  }
}

class _Header extends ConsumerWidget {
  const _Header({required this.heartbeat});

  final HeartbeatDetail heartbeat;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final l10n = context.l10n;
    final theme = Theme.of(context);
    final muted = theme.textTheme.bodyMedium?.copyWith(
      color: theme.colorScheme.onSurfaceVariant,
    );
    final lastPing = heartbeat.lastPingAt;

    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      spacing: 6,
      children: [
        StatusBadge(heartbeat.status),
        Text(
          l10n.heartbeatSummary(
            formatSeconds(heartbeat.periodSeconds),
            formatSeconds(heartbeat.graceSeconds),
          ),
          style: theme.textTheme.bodyLarge,
        ),
        if (heartbeat.status == MonitorStatus.pending)
          Text(l10n.heartbeatWaiting, style: muted)
        else
          Text(
            lastPing == null
                ? l10n.heartbeatNoPings
                : l10n.heartbeatLastPing(
                    formatRelative(l10n, lastPing, ref.watch(clockProvider)()),
                  ),
            style: muted,
          ),
        if (heartbeat.nextPingDueAt case final due?)
          Text(l10n.heartbeatNextDue(formatDateTime(l10n, due)), style: muted),
      ],
    );
  }
}

/// How to make the job call Yuzuy.
class _Setup extends ConsumerWidget {
  const _Setup({required this.pingPath});

  final String? pingPath;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final l10n = context.l10n;
    final path = pingPath;
    if (path == null) return Text(l10n.pingUrlUnreadable);

    final url = '${ref.watch(appConfigProvider).apiBaseUrl}$path';
    final theme = Theme.of(context);
    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      spacing: 8,
      children: [
        _CopyCard(label: l10n.pingUrl, value: url),
        _CopyCard(label: l10n.pingExample, value: pingCommand(url)),
        Text(
          l10n.pingHint,
          style: theme.textTheme.bodySmall?.copyWith(
            color: theme.colorScheme.onSurfaceVariant,
          ),
        ),
      ],
    );
  }
}

class _CopyCard extends StatelessWidget {
  const _CopyCard({required this.label, required this.value});

  final String label;
  final String value;

  Future<void> _copy(BuildContext context) async {
    await Clipboard.setData(ClipboardData(text: value));
    if (context.mounted) showMessage(context, context.l10n.copied);
  }

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    return Card(
      child: Padding(
        padding: const EdgeInsets.fromLTRB(14, 8, 4, 12),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Row(
              children: [
                Expanded(child: Text(label, style: theme.textTheme.labelLarge)),
                IconButton(
                  tooltip: context.l10n.copyField(label),
                  onPressed: () => _copy(context),
                  icon: const Icon(Icons.copy),
                ),
              ],
            ),
            Padding(
              padding: const EdgeInsets.only(right: 10),
              child: SelectableText(
                value,
                style: AppTheme.mono(theme.textTheme.bodySmall),
              ),
            ),
          ],
        ),
      ),
    );
  }
}

class _Events extends ConsumerWidget {
  const _Events({required this.heartbeatKey});

  final MonitorKey heartbeatKey;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final l10n = context.l10n;
    final provider = heartbeatEventsProvider(heartbeatKey);
    return switch (ref.watch(provider)) {
      AsyncValue(:final value?) when value.isEmpty => Text(
        l10n.heartbeatNoPings,
      ),
      AsyncValue(:final value?) => Column(
        children: [for (final event in value) _EventRow(event: event)],
      ),
      AsyncValue(isLoading: true) => const LoadingView(),
      AsyncValue(:final error?) => Column(
        children: [
          Text(errorMessage(l10n, error)),
          TextButton(
            onPressed: () => ref.invalidate(provider),
            child: Text(l10n.retry),
          ),
        ],
      ),
      _ => const LoadingView(),
    };
  }
}

class _EventRow extends StatelessWidget {
  const _EventRow({required this.event});

  final HeartbeatEvent event;

  @override
  Widget build(BuildContext context) {
    final l10n = context.l10n;
    final theme = Theme.of(context);
    return Padding(
      padding: const EdgeInsets.symmetric(vertical: 6),
      child: MergeSemantics(
        child: Row(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Icon(
              statusIcon(event.status),
              size: 18,
              semanticLabel: statusLabel(l10n, event.status),
              color: StatusColors.from(context).of(event.status).text,
            ),
            const SizedBox(width: 10),
            Expanded(
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Text(event.errorSummary ?? l10n.pingReceived),
                  Text(
                    formatDateTime(l10n, event.occurredAt),
                    style: theme.textTheme.bodySmall?.copyWith(
                      color: theme.colorScheme.onSurfaceVariant,
                    ),
                  ),
                ],
              ),
            ),
          ],
        ),
      ),
    );
  }
}
