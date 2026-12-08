import 'package:material_ui/material_ui.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:yuzuy/core/utils/formatters.dart';
import 'package:yuzuy/core/widgets/state_views.dart';
import 'package:yuzuy/features/monitors/presentation/monitors_providers.dart';
import 'package:yuzuy/features/teams/data/team_models.dart';
import 'package:yuzuy/features/teams/presentation/create_team_dialog.dart';
import 'package:yuzuy/features/teams/presentation/team_labels.dart';
import 'package:yuzuy/features/teams/presentation/team_projects.dart';
import 'package:yuzuy/features/teams/presentation/teams_providers.dart';

/// Teams, the members of the current one, and pending invitations.
class TeamsScreen extends ConsumerWidget {
  const TeamsScreen({super.key});

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final me = ref.watch(meProvider);

    return Scaffold(
      appBar: AppBar(title: const Text('Equipos e invitaciones')),
      floatingActionButton: me.hasValue
          ? FloatingActionButton.extended(
              onPressed: () => showCreateTeamDialog(context),
              icon: const Icon(Icons.group_add),
              label: const Text('Crear equipo'),
            )
          : null,
      body: SafeArea(
        child: AsyncView(
          value: me,
          onRetry: () => ref.invalidate(meProvider),
          builder: (data) => _TeamsBody(me: data),
        ),
      ),
    );
  }
}

class _TeamsBody extends ConsumerWidget {
  const _TeamsBody({required this.me});

  final Me me;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final active = ref.watch(activeTeamProvider);

    return RefreshIndicator(
      onRefresh: () async {
        if (active != null) {
          ref
            ..invalidate(teamDetailProvider(active.teamId))
            ..invalidate(projectsProvider(active.teamId));
        }
        await ref.read(meProvider.notifier).reload();
      },
      child: SingleChildScrollView(
        physics: const AlwaysScrollableScrollPhysics(),
        padding: const EdgeInsets.fromLTRB(16, 0, 16, 96),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            if (me.invitations.isNotEmpty) ...[
              const SectionTitle('Invitaciones pendientes'),
              for (final invitation in me.invitations)
                _InvitationCard(
                  key: ValueKey(invitation.invitationId),
                  invitation: invitation,
                ),
            ],
            const SectionTitle('Tus equipos'),
            if (me.teams.isEmpty)
              const Text('Todavía no perteneces a ningún equipo.')
            else
              Card(
                child: Column(
                  children: [
                    for (final team in me.teams)
                      _TeamTile(
                        team: team,
                        selected: team.teamId == active?.teamId,
                      ),
                  ],
                ),
              ),
            if (active != null) ...[
              SectionTitle('Miembros de ${active.name}'),
              _Members(teamId: active.teamId, myUserId: me.userId),
              SectionTitle('Proyectos de ${active.name}'),
              TeamProjects(teamId: active.teamId),
            ],
          ],
        ),
      ),
    );
  }
}

class _InvitationCard extends ConsumerStatefulWidget {
  const _InvitationCard({required this.invitation, super.key});

  final Invitation invitation;

  @override
  ConsumerState<_InvitationCard> createState() => _InvitationCardState();
}

class _InvitationCardState extends ConsumerState<_InvitationCard> {
  var _busy = false;

  Future<void> _run(Future<void> Function() action) async {
    setState(() => _busy = true);
    // The card disappears on success, so keep the messenger.
    final messenger = ScaffoldMessenger.of(context);
    try {
      await action();
    } on Object catch (error) {
      messenger.showSnackBar(SnackBar(content: Text(errorMessage(error))));
    }
    if (mounted) setState(() => _busy = false);
  }

  Future<void> _accept() {
    final messenger = ScaffoldMessenger.of(context);
    final me = ref.read(meProvider.notifier);
    return _run(() async {
      final team = await me.accept(widget.invitation.invitationId);
      messenger.showSnackBar(
        SnackBar(content: Text('Te has unido a ${team.name}.')),
      );
    });
  }

  Future<void> _decline() async {
    final confirmed = await showDialog<bool>(
      context: context,
      builder: (context) => AlertDialog(
        title: Text('¿Rechazar «${widget.invitation.team.name}»?'),
        content: const Text(
          'La invitación se elimina. Tendrán que volver a invitarte.',
        ),
        actions: [
          TextButton(
            onPressed: () => Navigator.of(context).pop(false),
            child: const Text('Cancelar'),
          ),
          TextButton(
            onPressed: () => Navigator.of(context).pop(true),
            child: const Text('Rechazar invitación'),
          ),
        ],
      ),
    );
    if (confirmed != true || !mounted) return;
    final me = ref.read(meProvider.notifier);
    await _run(() => me.decline(widget.invitation.invitationId));
  }

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    final invitation = widget.invitation;
    return Padding(
      padding: const EdgeInsets.only(bottom: 8),
      child: Card(
        color: theme.colorScheme.secondaryContainer,
        child: Padding(
          padding: const EdgeInsets.fromLTRB(16, 12, 12, 8),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Text(invitation.team.name, style: theme.textTheme.titleMedium),
              const SizedBox(height: 2),
              Text(
                'Invitación de ${invitation.invitedBy ?? 'Alguien'} · '
                'caduca el ${formatDate(invitation.expiresAt)}',
              ),
              const SizedBox(height: 8),
              Align(
                alignment: Alignment.centerRight,
                child: Wrap(
                  spacing: 8,
                  children: [
                    TextButton(
                      onPressed: _busy ? null : _decline,
                      style: TextButton.styleFrom(
                        foregroundColor: theme.colorScheme.onSecondaryContainer,
                      ),
                      child: const Text('Rechazar'),
                    ),
                    FilledButton(
                      onPressed: _busy ? null : _accept,
                      child: const Text('Aceptar'),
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

class _TeamTile extends ConsumerWidget {
  const _TeamTile({required this.team, required this.selected});

  final TeamSummary team;
  final bool selected;

  @override
  Widget build(BuildContext context, WidgetRef ref) => ListTile(
    key: Key('team-tile-${team.name}'),
    selected: selected,
    leading: Icon(
      selected ? Icons.radio_button_checked : Icons.radio_button_unchecked,
    ),
    title: Text(team.name),
    subtitle: Text(
      '${roleLabel(team.role)} · ${memberCountLabel(team.memberCount)}',
    ),
    onTap: () => ref.read(selectedTeamIdProvider.notifier).select(team.teamId),
  );
}

class _Members extends ConsumerWidget {
  const _Members({required this.teamId, required this.myUserId});

  final String teamId;
  final String myUserId;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final provider = teamDetailProvider(teamId);
    final team = ref.watch(provider);

    return switch (team) {
      AsyncValue(:final value?) => Card(
        child: Column(
          children: [
            for (final member in value.members)
              _MemberTile(member: member, isMe: member.userId == myUserId),
          ],
        ),
      ),
      AsyncValue(isLoading: true) => const LoadingView(),
      AsyncValue(:final error?) => Column(
        children: [
          Text(errorMessage(error)),
          TextButton(
            onPressed: () => ref.invalidate(provider),
            child: const Text('Reintentar'),
          ),
        ],
      ),
      _ => const LoadingView(),
    };
  }
}

class _MemberTile extends StatelessWidget {
  const _MemberTile({required this.member, required this.isMe});

  final TeamMember member;
  final bool isMe;

  @override
  Widget build(BuildContext context) {
    final name = member.displayName ?? member.email ?? 'Sin nombre';
    final email = member.email;
    return ListTile(
      leading: CircleAvatar(
        child: Text(name.isEmpty ? '?' : name.characters.first.toUpperCase()),
      ),
      title: Text(name),
      subtitle: email == null && !isMe
          ? null
          : Text([if (isMe) 'Tú', ?email].join(' · ')),
      trailing: Text(
        roleLabel(member.role),
        style: Theme.of(context).textTheme.labelMedium,
      ),
    );
  }
}
