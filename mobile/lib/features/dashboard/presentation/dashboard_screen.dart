import 'package:material_ui/material_ui.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';
import 'package:yuzuy/core/models/monitored.dart';
import 'package:yuzuy/core/providers.dart';
import 'package:yuzuy/core/routing/routes.dart';
import 'package:yuzuy/core/widgets/state_views.dart';
import 'package:yuzuy/features/dashboard/data/team_health.dart';
import 'package:yuzuy/features/dashboard/presentation/dashboard_providers.dart';
import 'package:yuzuy/features/dashboard/presentation/health_banner.dart';
import 'package:yuzuy/features/dashboard/presentation/monitor_card.dart';
import 'package:yuzuy/features/heartbeats/data/heartbeat_models.dart';
import 'package:yuzuy/features/heartbeats/presentation/heartbeat_card.dart';
import 'package:yuzuy/features/heartbeats/presentation/heartbeats_providers.dart';
import 'package:yuzuy/features/monitors/data/monitor_models.dart';
import 'package:yuzuy/features/monitors/presentation/monitors_providers.dart';
import 'package:yuzuy/features/settings/presentation/profile_sync.dart';
import 'package:yuzuy/features/teams/data/team_models.dart';
import 'package:yuzuy/features/teams/presentation/create_team_dialog.dart';
import 'package:yuzuy/features/teams/presentation/team_selector.dart';
import 'package:yuzuy/features/teams/presentation/teams_providers.dart';
import 'package:yuzuy/l10n/l10n.dart';

class DashboardScreen extends ConsumerWidget {
  const DashboardScreen({super.key});

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    ref.watch(profileSyncProvider);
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
              tooltip: context.l10n.incidents,
              onPressed: () => context.push(Routes.incidents(team.teamId)),
              icon: const Icon(Icons.notifications_active_outlined),
            ),
          IconButton(
            tooltip: context.l10n.teamsTitle,
            onPressed: () => context.push(Routes.teams),
            icon: Badge.count(
              count: invitations,
              isLabelVisible: invitations > 0,
              child: const Icon(Icons.group),
            ),
          ),
          IconButton(
            tooltip: context.l10n.settingsTitle,
            onPressed: () => context.push(Routes.settings),
            icon: const Icon(Icons.settings_outlined),
          ),
        ],
      ),
      floatingActionButton: team == null
          ? null
          : FloatingActionButton.extended(
              onPressed: () => _showCreateSheet(context, team.teamId),
              icon: const Icon(Icons.add),
              label: Text(context.l10n.newMonitor),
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

/// Asks what to watch: a URL, or a job that calls Yuzuy.
Future<void> _showCreateSheet(BuildContext context, String teamId) async {
  final route = await showModalBottomSheet<String>(
    context: context,
    showDragHandle: true,
    isScrollControlled: true,
    builder: (context) => SafeArea(
      child: SingleChildScrollView(
        child: Column(
          mainAxisSize: MainAxisSize.min,
          children: [
            ListTile(
              leading: const Icon(Icons.public),
              title: Text(context.l10n.createHttpMonitor),
              subtitle: Text(context.l10n.createHttpMonitorHint),
              onTap: () => Navigator.of(context).pop(Routes.newMonitor(teamId)),
            ),
            ListTile(
              leading: const Icon(Icons.schedule_send),
              title: Text(context.l10n.heartbeat),
              subtitle: Text(context.l10n.createHeartbeatHint),
              onTap: () =>
                  Navigator.of(context).pop(Routes.newHeartbeat(teamId)),
            ),
            const SizedBox(height: 8),
          ],
        ),
      ),
    ),
  );
  if (route != null && context.mounted) await context.push(route);
}

class _DemoTag extends StatelessWidget {
  const _DemoTag();

  @override
  Widget build(BuildContext context) {
    final scheme = Theme.of(context).colorScheme;
    return Semantics(
      label: context.l10n.demoModeBadge,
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
          context.l10n.pendingInvitationsNotice(count),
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
          title: context.l10n.createFirstTeam,
          message: context.l10n.createFirstTeamHint,
          action: FilledButton(
            onPressed: () => showCreateTeamDialog(context),
            child: Text(context.l10n.createTeam),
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
    final heartbeats = ref.watch(heartbeatsProvider(team.teamId));

    Future<void> refresh() async {
      ref
        ..invalidate(monitorsProvider(team.teamId))
        ..invalidate(heartbeatsProvider(team.teamId))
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
      builder: (data) {
        // "All up" must not show before the heartbeats are known.
        if (!heartbeats.hasValue && !heartbeats.hasError) {
          return const LoadingView();
        }
        return RefreshIndicator(
          onRefresh: refresh,
          child: _MonitorList(
            team: team,
            monitors: [...data, ...?heartbeats.value],
            // A failed refresh of the monitors is already on screen.
            heartbeatsError: monitors.hasError ? null : heartbeats.error,
            invitations: invitations,
          ),
        );
      },
    );
  }
}

class _MonitorList extends ConsumerWidget {
  const _MonitorList({
    required this.team,
    required this.monitors,
    required this.heartbeatsError,
    required this.invitations,
  });

  final TeamSummary team;
  final List<Monitored> monitors;
  final Object? heartbeatsError;
  final int invitations;

  Widget _card(BuildContext context, Monitored monitor) {
    final key = Key('monitor-card-${monitor.name}');
    return switch (monitor) {
      HeartbeatSummary() => HeartbeatCard(
        key: key,
        heartbeat: monitor,
        onTap: () =>
            context.push(Routes.heartbeat(team.teamId, monitor.monitorId)),
      ),
      MonitorSummary() => MonitorCard(
        key: key,
        monitor: monitor,
        onTap: () =>
            context.push(Routes.monitor(team.teamId, monitor.monitorId)),
      ),
      _ => const SizedBox.shrink(),
    };
  }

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
        if (heartbeatsError case final error?)
          _HeartbeatsError(
            error: error,
            onRetry: () => ref.invalidate(heartbeatsProvider(team.teamId)),
          ),
        if (monitors.isEmpty)
          Padding(
            padding: const EdgeInsets.only(top: 64),
            child: MessageView(
              icon: Icons.monitor_heart,
              title: context.l10n.noMonitorsYet,
              message: context.l10n.noMonitorsYetHint,
              action: FilledButton(
                onPressed: () => _showCreateSheet(context, team.teamId),
                child: Text(context.l10n.createFirstMonitor),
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
                    label: Text(context.l10n.filterAll),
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
            Padding(
              padding: const EdgeInsets.all(32),
              child: Text(
                context.l10n.noMonitorsInProject,
                textAlign: TextAlign.center,
              ),
            ),
          for (final monitor in visible)
            Padding(
              padding: const EdgeInsets.only(bottom: 8),
              child: _card(context, monitor),
            ),
        ],
      ],
    );
  }
}

/// The list and its summary are incomplete without the heartbeats.
class _HeartbeatsError extends StatelessWidget {
  const _HeartbeatsError({required this.error, required this.onRetry});

  final Object error;
  final VoidCallback onRetry;

  @override
  Widget build(BuildContext context) {
    final scheme = Theme.of(context).colorScheme;
    return Card(
      color: scheme.errorContainer,
      child: ListTile(
        title: Text(
          context.l10n.heartbeatsFailed,
          style: TextStyle(color: scheme.onErrorContainer),
        ),
        subtitle: Text(
          errorMessage(context.l10n, error),
          style: TextStyle(color: scheme.onErrorContainer),
        ),
        trailing: TextButton(
          onPressed: onRetry,
          style: TextButton.styleFrom(foregroundColor: scheme.onErrorContainer),
          child: Text(context.l10n.retry),
        ),
      ),
    );
  }
}
