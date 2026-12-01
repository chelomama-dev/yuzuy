import 'package:material_ui/material_ui.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';
import 'package:yuzuy/core/providers.dart';
import 'package:yuzuy/core/routing/routes.dart';
import 'package:yuzuy/core/widgets/state_views.dart';
import 'package:yuzuy/features/dashboard/data/team_health.dart';
import 'package:yuzuy/features/dashboard/presentation/dashboard_providers.dart';
import 'package:yuzuy/features/dashboard/presentation/health_banner.dart';
import 'package:yuzuy/features/dashboard/presentation/monitor_card.dart';
import 'package:yuzuy/features/monitors/data/monitor_models.dart';
import 'package:yuzuy/features/monitors/presentation/monitors_providers.dart';
import 'package:yuzuy/features/teams/data/team_models.dart';
import 'package:yuzuy/features/teams/presentation/create_team_dialog.dart';
import 'package:yuzuy/features/teams/presentation/team_selector.dart';
import 'package:yuzuy/features/teams/presentation/teams_providers.dart';

class DashboardScreen extends ConsumerWidget {
  const DashboardScreen({super.key});

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final me = ref.watch(meProvider);
    final team = ref.watch(activeTeamProvider);
    final invitations = me.value?.invitations.length ?? 0;

    return Scaffold(
      appBar: AppBar(
        titleSpacing: 4,
        title: team == null
            ? const Padding(
                padding: EdgeInsets.only(left: 12),
                child: Text('Yuzuy'),
              )
            : TeamSelectorButton(team: team),
        actions: [
          if (ref.watch(appConfigProvider).demoMode) const _DemoTag(),
          if (team != null)
            IconButton(
              tooltip: 'Incidentes',
              onPressed: () => context.push(Routes.incidents(team.teamId)),
              icon: const Icon(Icons.notifications_active_outlined),
            ),
          IconButton(
            tooltip: 'Equipos e invitaciones',
            onPressed: () => context.push(Routes.teams),
            icon: Badge.count(
              count: invitations,
              isLabelVisible: invitations > 0,
              child: const Icon(Icons.group),
            ),
          ),
          IconButton(
            tooltip: 'Ajustes',
            onPressed: () => context.push(Routes.settings),
            icon: const Icon(Icons.settings_outlined),
          ),
        ],
      ),
      floatingActionButton: team == null
          ? null
          : FloatingActionButton.extended(
              onPressed: () => context.push(Routes.newMonitor(team.teamId)),
              icon: const Icon(Icons.add),
              label: const Text('Nuevo monitor'),
            ),
      body: SafeArea(
        child: AsyncView(
          value: me,
          onRetry: () => ref.invalidate(meProvider),
          // The monitor list reports its own failed refreshes.
          reportStale: team == null,
          builder: (data) => team == null
              ? _NoTeam(invitations: data.invitations)
              : _TeamDashboard(
                  team: team,
                  invitations: data.invitations.length,
                ),
        ),
      ),
    );
  }
}

class _DemoTag extends StatelessWidget {
  const _DemoTag();

  @override
  Widget build(BuildContext context) {
    final scheme = Theme.of(context).colorScheme;
    return Semantics(
      label: 'Modo demostración',
      child: DecoratedBox(
        decoration: ShapeDecoration(
          shape: StadiumBorder(side: BorderSide(color: scheme.outline)),
        ),
        child: Padding(
          padding: const EdgeInsets.symmetric(horizontal: 8, vertical: 2),
          child: Text(
            'Demo',
            textScaler: MediaQuery.textScalerOf(context)
                .clamp(maxScaleFactor: 1.3),
            style: Theme.of(context).textTheme.labelSmall,
          ),
        ),
      ),
    );
  }
}

class _InvitationNotice extends StatelessWidget {
  const _InvitationNotice({required this.count});

  final int count;

  @override
  Widget build(BuildContext context) {
    final scheme = Theme.of(context).colorScheme;
    return Card(
      color: scheme.secondaryContainer,
      child: ListTile(
        leading: Icon(Icons.mail, color: scheme.onSecondaryContainer),
        title: Text(
          count == 1
              ? 'Tienes 1 invitación pendiente'
              : 'Tienes $count invitaciones pendientes',
          style: TextStyle(color: scheme.onSecondaryContainer),
        ),
        trailing: Icon(Icons.chevron_right, color: scheme.onSecondaryContainer),
        onTap: () => context.push(Routes.teams),
      ),
    );
  }
}

class _NoTeam extends StatelessWidget {
  const _NoTeam({required this.invitations});

  final List<Invitation> invitations;

  @override
  Widget build(BuildContext context) => Column(
    children: [
      if (invitations.isNotEmpty)
        Padding(
          padding: const EdgeInsets.all(16),
          child: _InvitationNotice(count: invitations.length),
        ),
      Expanded(
        child: MessageView(
          icon: Icons.group_add,
          title: 'Crea tu primer equipo',
          message:
              'Los monitores pertenecen a un equipo. Créalo para empezar o '
              'acepta una invitación.',
          action: FilledButton(
            onPressed: () => showCreateTeamDialog(context),
            child: const Text('Crear equipo'),
          ),
        ),
      ),
    ],
  );
}

class _TeamDashboard extends ConsumerWidget {
  const _TeamDashboard({required this.team, required this.invitations});

  final TeamSummary team;
  final int invitations;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final monitors = ref.watch(monitorsProvider(team.teamId));

    Future<void> refresh() async {
      ref
        ..invalidate(monitorsProvider(team.teamId))
        ..invalidate(projectsProvider(team.teamId));
      await ref.read(meProvider.notifier).reload();
      try {
        await ref.read(monitorsProvider(team.teamId).future);
      } on Object {
        // The view shows the failure.
      }
    }

    return AsyncView(
      value: monitors,
      onRetry: () => ref.invalidate(monitorsProvider(team.teamId)),
      builder: (data) => RefreshIndicator(
        onRefresh: refresh,
        child: _MonitorList(
          team: team,
          monitors: data,
          invitations: invitations,
        ),
      ),
    );
  }
}

class _MonitorList extends ConsumerWidget {
  const _MonitorList({
    required this.team,
    required this.monitors,
    required this.invitations,
  });

  final TeamSummary team;
  final List<MonitorSummary> monitors;
  final int invitations;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final projects =
        ref.watch(projectsProvider(team.teamId)).value ?? const <Project>[];
    final selected = ref.watch(projectFilterProvider);
    // The selected project may have been deleted elsewhere.
    final filter = projects.any((p) => p.projectId == selected)
        ? selected
        : null;
    final visible = sortByUrgency([
      for (final monitor in monitors)
        if (filter == null || monitor.projectId == filter) monitor,
    ]);

    return ListView(
      physics: const AlwaysScrollableScrollPhysics(),
      padding: const EdgeInsets.fromLTRB(16, 8, 16, 96),
      children: [
        if (invitations > 0) ...[
          _InvitationNotice(count: invitations),
          const SizedBox(height: 8),
        ],
        if (monitors.isEmpty)
          Padding(
            padding: const EdgeInsets.only(top: 64),
            child: MessageView(
              icon: Icons.monitor_heart,
              title: 'Aún no hay monitores',
              message:
                  'Añade tu primera URL, o pega un comando cURL, y Yuzuy la '
                  'vigilará por ti.',
              action: FilledButton(
                onPressed: () => context.push(Routes.newMonitor(team.teamId)),
                child: const Text('Crear el primer monitor'),
              ),
            ),
          )
        else ...[
          HealthBanner(health: TeamHealth.of(monitors)),
          if (projects.isNotEmpty)
            SingleChildScrollView(
              scrollDirection: Axis.horizontal,
              padding: const EdgeInsets.symmetric(vertical: 8),
              child: Row(
                spacing: 8,
                children: [
                  FilterChip(
                    label: const Text('Todos'),
                    selected: filter == null,
                    onSelected: (_) =>
                        ref.read(projectFilterProvider.notifier).select(null),
                  ),
                  for (final project in projects)
                    FilterChip(
                      label: Text(project.name),
                      selected: filter == project.projectId,
                      onSelected: (_) => ref
                          .read(projectFilterProvider.notifier)
                          .select(project.projectId),
                    ),
                ],
              ),
            )
          else
            const SizedBox(height: 12),
          if (visible.isEmpty)
            const Padding(
              padding: EdgeInsets.all(32),
              child: Text(
                'No hay monitores en este proyecto.',
                textAlign: TextAlign.center,
              ),
            ),
          for (final monitor in visible)
            Padding(
              padding: const EdgeInsets.only(bottom: 8),
              child: MonitorCard(
                key: Key('monitor-card-${monitor.name}'),
                monitor: monitor,
                onTap: () => context.push(
                  Routes.monitor(team.teamId, monitor.monitorId),
                ),
              ),
            ),
        ],
      ],
    );
  }
}
