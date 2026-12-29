import 'package:material_ui/material_ui.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';
import 'package:yuzuy/app/theme.dart';
import 'package:yuzuy/core/providers.dart';
import 'package:yuzuy/core/routing/routes.dart';
import 'package:yuzuy/core/utils/formatters.dart';
import 'package:yuzuy/core/widgets/state_views.dart';
import 'package:yuzuy/features/incidents/data/incident_models.dart';
import 'package:yuzuy/features/incidents/presentation/incident_badges.dart';
import 'package:yuzuy/features/incidents/presentation/incidents_providers.dart';
import 'package:yuzuy/features/incidents/presentation/snapshot_diff_view.dart';
import 'package:yuzuy/l10n/l10n.dart';

class IncidentDetailScreen extends ConsumerStatefulWidget {
  const IncidentDetailScreen({
    required this.teamId,
    required this.incidentId,
    super.key,
  });

  final String teamId;
  final String incidentId;

  @override
  ConsumerState<IncidentDetailScreen> createState() =>
      _IncidentDetailScreenState();
}

class _IncidentDetailScreenState extends ConsumerState<IncidentDetailScreen> {
  var _acknowledging = false;

  IncidentKey get _key =>
      (teamId: widget.teamId, incidentId: widget.incidentId);

  Future<void> _acknowledge() async {
    setState(() => _acknowledging = true);
    try {
      await ref.read(incidentActionsProvider).acknowledge(_key);
      if (mounted) showMessage(context, context.l10n.incidentAcknowledged);
    } on Object catch (error) {
      ref.invalidate(incidentDetailProvider(_key));
      if (mounted) showMessage(context, errorMessage(context.l10n, error));
    }
    if (mounted) setState(() => _acknowledging = false);
  }

  Future<void> _refresh() async {
    ref.invalidate(incidentDetailProvider(_key));
    try {
      await ref.read(incidentDetailProvider(_key).future);
    } on Object {
      // Shown by AsyncView.
    }
  }

  @override
  Widget build(BuildContext context) {
    final detail = ref.watch(incidentDetailProvider(_key));

    return Scaffold(
      appBar: AppBar(title: Text(context.l10n.incidentDetail)),
      body: SafeArea(
        child: AsyncView(
          value: detail,
          onRetry: () => ref.invalidate(incidentDetailProvider(_key)),
          builder: (incident) => RefreshIndicator(
            onRefresh: _refresh,
            child: SingleChildScrollView(
              physics: const AlwaysScrollableScrollPhysics(),
              padding: const EdgeInsets.fromLTRB(16, 8, 16, 32),
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.stretch,
                children: [
                  _IncidentHeader(teamId: widget.teamId, incident: incident),
                  if (incident.isOpen && !incident.isAcknowledged) ...[
                    const SizedBox(height: 16),
                    FilledButton.icon(
                      onPressed: _acknowledging ? null : _acknowledge,
                      icon: _acknowledging
                          ? const SizedBox.square(
                              dimension: 18,
                              child: CircularProgressIndicator(strokeWidth: 2),
                            )
                          : const Icon(Icons.check),
                      label: Text(context.l10n.acknowledgeIncident),
                    ),
                  ],
                  SectionTitle(context.l10n.timeline),
                  _TimelineCard(incident: incident),
                  if (incident.monitorKind == MonitorKind.http) ...[
                    SectionTitle(context.l10n.responseComparison),
                    SnapshotDiffView(
                      lastOk: incident.lastOkSnapshot,
                      failure: incident.failureSnapshot,
                    ),
                  ],
                ],
              ),
            ),
          ),
        ),
      ),
    );
  }
}

class _IncidentHeader extends StatelessWidget {
  const _IncidentHeader({required this.teamId, required this.incident});

  final String teamId;
  final IncidentDetail incident;

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    final colors = StatusColors.from(context);
    final severityColor = incident.severity == IncidentSeverity.down
        ? colors.down.text
        : colors.degraded.text;

    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      spacing: 8,
      children: [
        Wrap(
          spacing: 6,
          runSpacing: 6,
          children: [
            IncidentSeverityBadge(incident.severity),
            IncidentStatusBadge(incident.status),
            if (incident.isAcknowledged) const AcknowledgedBadge(),
          ],
        ),
        InkWell(
          onTap: () => context.push(switch (incident.monitorKind) {
            MonitorKind.http => Routes.monitor(teamId, incident.monitorId),
            MonitorKind.heartbeat => Routes.heartbeat(
              teamId,
              incident.monitorId,
            ),
          }),
          borderRadius: BorderRadius.circular(8),
          child: Padding(
            padding: const EdgeInsets.symmetric(vertical: 2),
            child: Row(
              mainAxisSize: MainAxisSize.min,
              children: [
                Flexible(
                  child: Text(
                    incident.monitorName,
                    style: theme.textTheme.headlineSmall,
                  ),
                ),
                const SizedBox(width: 4),
                Icon(
                  Icons.open_in_new,
                  size: 18,
                  color: theme.colorScheme.primary,
                ),
              ],
            ),
          ),
        ),
        if (incident.monitorUrl.isNotEmpty)
          SelectableText(
            incident.monitorUrl,
            style: AppTheme.mono(theme.textTheme.bodyMedium)
                .copyWith(color: theme.colorScheme.onSurfaceVariant),
          ),
        if (incident.errorSummary case final summary?)
          Text(
            summary,
            style: theme.textTheme.bodyLarge?.copyWith(color: severityColor),
          ),
      ],
    );
  }
}

class _TimelineCard extends ConsumerWidget {
  const _TimelineCard({required this.incident});

  final IncidentDetail incident;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final l10n = context.l10n;
    final now = ref.watch(clockProvider)();
    final acknowledgedAt = incident.acknowledgedAt;
    final acknowledgedBy = incident.acknowledgedBy?.displayName ?? l10n.someone;
    final resolvedAt = incident.resolvedAt;

    return Card(
      child: Padding(
        padding: const EdgeInsets.all(14),
        child: Column(
          spacing: 10,
          children: [
            _TimelineRow(
              icon: Icons.flag_outlined,
              label: l10n.timelineStart,
              value:
                  '${formatDateTime(l10n, incident.startedAt)} '
                  '(${formatRelative(l10n, incident.startedAt, now)})',
            ),
            _TimelineRow(
              icon: Icons.verified_user_outlined,
              label: l10n.acknowledgedBy,
              value: acknowledgedAt == null
                  ? l10n.notAcknowledged
                  : '$acknowledgedBy · ${formatDateTime(l10n, acknowledgedAt)}',
            ),
            _TimelineRow(
              icon: Icons.check_circle_outline,
              label: l10n.incidentResolved,
              value: resolvedAt == null
                  ? l10n.ongoing
                  : '${formatDateTime(l10n, resolvedAt)} '
                        '(${formatRelative(l10n, resolvedAt, now)})',
            ),
          ],
        ),
      ),
    );
  }
}

class _TimelineRow extends StatelessWidget {
  const _TimelineRow({
    required this.icon,
    required this.label,
    required this.value,
  });

  final IconData icon;
  final String label;
  final String value;

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    return Row(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Icon(icon, size: 18, color: theme.colorScheme.onSurfaceVariant),
        const SizedBox(width: 10),
        Expanded(
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Text(
                label,
                style: theme.textTheme.labelMedium?.copyWith(
                  color: theme.colorScheme.onSurfaceVariant,
                ),
              ),
              Text(value, style: theme.textTheme.bodyMedium),
            ],
          ),
        ),
      ],
    );
  }
}
