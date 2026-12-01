import 'package:material_ui/material_ui.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';
import 'package:yuzuy/core/providers.dart';
import 'package:yuzuy/core/routing/routes.dart';
import 'package:yuzuy/core/utils/formatters.dart';
import 'package:yuzuy/core/widgets/state_views.dart';
import 'package:yuzuy/features/incidents/data/incident_models.dart';
import 'package:yuzuy/features/incidents/presentation/incident_badges.dart';
import 'package:yuzuy/features/incidents/presentation/incidents_providers.dart';

class IncidentsListScreen extends ConsumerStatefulWidget {
  const IncidentsListScreen({required this.teamId, this.monitorId, super.key});

  final String teamId;
  final String? monitorId;

  @override
  ConsumerState<IncidentsListScreen> createState() =>
      _IncidentsListScreenState();
}

class _IncidentsListScreenState extends ConsumerState<IncidentsListScreen> {
  IncidentStatus? _statusFilter;

  IncidentsQuery get _query => (
    teamId: widget.teamId,
    monitorId: widget.monitorId,
    status: _statusFilter,
  );

  Future<void> _refresh() async {
    ref.invalidate(incidentsProvider(_query));
    try {
      await ref.read(incidentsProvider(_query).future);
    } on Object {
      // Shown by AsyncView.
    }
  }

  @override
  Widget build(BuildContext context) {
    final incidents = ref.watch(incidentsProvider(_query));

    return Scaffold(
      appBar: AppBar(title: const Text('Incidentes')),
      body: SafeArea(
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            SingleChildScrollView(
              scrollDirection: Axis.horizontal,
              padding: const EdgeInsets.fromLTRB(16, 8, 16, 8),
              child: Row(
                spacing: 8,
                children: [
                  FilterChip(
                    label: const Text('Todos'),
                    selected: _statusFilter == null,
                    onSelected: (_) => setState(() => _statusFilter = null),
                  ),
                  FilterChip(
                    label: const Text('Abiertos'),
                    selected: _statusFilter == IncidentStatus.open,
                    onSelected: (_) =>
                        setState(() => _statusFilter = IncidentStatus.open),
                  ),
                  FilterChip(
                    label: const Text('Resueltos'),
                    selected: _statusFilter == IncidentStatus.resolved,
                    onSelected: (_) =>
                        setState(() => _statusFilter = IncidentStatus.resolved),
                  ),
                ],
              ),
            ),
            Expanded(
              child: AsyncView(
                value: incidents,
                onRetry: () => ref.invalidate(incidentsProvider(_query)),
                builder: (data) => RefreshIndicator(
                  onRefresh: _refresh,
                  child: data.isEmpty
                      ? ListView(
                          physics: const AlwaysScrollableScrollPhysics(),
                          children: [
                            Padding(
                              padding: const EdgeInsets.only(top: 64),
                              child: MessageView(
                                icon: Icons.check_circle_outline,
                                title: switch (_statusFilter) {
                                  null => 'No hay incidentes',
                                  IncidentStatus.open =>
                                    'No hay incidentes abiertos',
                                  IncidentStatus.resolved =>
                                    'No hay incidentes resueltos',
                                },
                                message:
                                    'Cuando un monitor falle o se degrade, '
                                    'el incidente aparecerá aquí.',
                              ),
                            ),
                          ],
                        )
                      : ListView.separated(
                          physics: const AlwaysScrollableScrollPhysics(),
                          padding: const EdgeInsets.fromLTRB(16, 4, 16, 24),
                          itemCount: data.length,
                          separatorBuilder: (_, _) => const SizedBox(height: 8),
                          itemBuilder: (context, index) {
                            final incident = data[index];
                            return _IncidentCard(
                              incident: incident,
                              onTap: () => context.push(
                                Routes.incident(
                                  widget.teamId,
                                  incident.incidentId,
                                ),
                              ),
                            );
                          },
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

class _IncidentCard extends ConsumerWidget {
  const _IncidentCard({required this.incident, required this.onTap});

  final IncidentSummary incident;
  final VoidCallback onTap;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final theme = Theme.of(context);
    final muted = theme.textTheme.bodySmall?.copyWith(
      color: theme.colorScheme.onSurfaceVariant,
    );
    final now = ref.watch(clockProvider)();

    return Card(
      key: Key('incident-card-${incident.incidentId}'),
      child: InkWell(
        onTap: onTap,
        child: Padding(
          padding: const EdgeInsets.all(14),
          child: Column(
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
              Text(incident.monitorName, style: theme.textTheme.titleMedium),
              if (incident.errorSummary case final summary?)
                Text(
                  summary,
                  style: theme.textTheme.bodyMedium?.copyWith(
                    color: theme.colorScheme.onSurfaceVariant,
                  ),
                  maxLines: 2,
                  overflow: TextOverflow.ellipsis,
                ),
              Text(
                '${formatRelative(incident.startedAt, now)} · '
                '${formatDateTime(incident.startedAt)}',
                style: muted,
              ),
            ],
          ),
        ),
      ),
    );
  }
}
