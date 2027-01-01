import 'package:material_ui/material_ui.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';
import 'package:yuzuy/core/routing/routes.dart';
import 'package:yuzuy/core/utils/formatters.dart';
import 'package:yuzuy/core/widgets/state_views.dart';
import 'package:yuzuy/features/monitors/presentation/monitors_providers.dart';
import 'package:yuzuy/features/teams/data/team_models.dart';
import 'package:yuzuy/features/teams/presentation/create_team_dialog.dart';
import 'package:yuzuy/features/teams/presentation/team_labels.dart';
import 'package:yuzuy/features/teams/presentation/team_projects.dart';
import 'package:yuzuy/features/teams/presentation/teams_providers.dart';
import 'package:yuzuy/l10n/l10n.dart';

/// Teams, the members of the current one, and pending invitations.
class TeamsScreen extends ConsumerWidget {
  const TeamsScreen({super.key});

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final me = ref.watch(meProvider);

    return Scaffold(
      appBar: AppBar(title: Text(context.l10n.teamsTitle)),
      floatingActionButton: me.hasValue
          ? FloatingActionButton.extended(
              onPressed: () => showCreateTeamDialog(context),
              icon: const Icon(Icons.group_add),
              label: Text(context.l10n.createTeam),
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
              SectionTitle(context.l10n.pendingInvitations),
              for (final invitation in me.invitations)
                _InvitationCard(
                  key: ValueKey(invitation.invitationId),
                  invitation: invitation,
                ),
            ],
            SectionTitle(context.l10n.yourTeams),
            if (me.teams.isEmpty)
              Text(context.l10n.noTeamsYet)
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
              SectionTitle(context.l10n.teamMembers(active.name)),
              _Members(teamId: active.teamId, myUserId: me.userId),
              const SizedBox(height: 8),
              Card(
                child: ListTile(
                  key: const Key('alert-channels-tile'),
                  leading: const Icon(Icons.campaign_outlined),
                  title: Text(context.l10n.alertChannels),
                  subtitle: Text(context.l10n.alertChannelsSubtitle),
                  trailing: const Icon(Icons.chevron_right),
                  onTap: () =>
                      context.push(Routes.alertChannels(active.teamId)),
                ),
              ),
              SectionTitle(context.l10n.teamProjects(active.name)),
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
    final l10n = context.l10n;
    try {
      await action();
    } on Object catch (error) {
      messenger.showSnackBar(
        SnackBar(content: Text(errorMessage(l10n, error))),
      );
    }
    if (mounted) setState(() => _busy = false);
  }

  Future<void> _accept() {
    final messenger = ScaffoldMessenger.of(context);
    final l10n = context.l10n;
    final me = ref.read(meProvider.notifier);
    return _run(() async {
      final team = await me.accept(widget.invitation.invitationId);
      messenger.showSnackBar(
        SnackBar(content: Text(l10n.joinedTeam(team.name))),
      );
    });
  }

  Future<void> _decline() async {
    final confirmed = await showDialog<bool>(
      context: context,
      builder: (context) => AlertDialog(
        title: Text(
          context.l10n.declineInvitationTitle(widget.invitation.team.name),
        ),
        content: Text(context.l10n.declineInvitationBody),
        actions: [
          TextButton(
            onPressed: () => Navigator.of(context).pop(false),
            child: Text(context.l10n.cancel),
          ),
          TextButton(
            onPressed: () => Navigator.of(context).pop(true),
            child: Text(context.l10n.declineInvitation),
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
                context.l10n.invitationFrom(
                  invitation.invitedBy ?? context.l10n.someone,
                  formatDate(context.l10n, invitation.expiresAt),
                ),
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
                      child: Text(context.l10n.decline),
                    ),
                    FilledButton(
                      onPressed: _busy ? null : _accept,
                      child: Text(context.l10n.accept),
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
      '${roleLabel(context.l10n, team.role)} · '
      '${memberCountLabel(context.l10n, team.memberCount)}',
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
          Text(errorMessage(context.l10n, error)),
          TextButton(
            onPressed: () => ref.invalidate(provider),
            child: Text(context.l10n.retry),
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
    final name = member.displayName ?? member.email ?? context.l10n.noName;
    final email = member.email;
    return ListTile(
      leading: CircleAvatar(
        child: Text(name.isEmpty ? '?' : name.characters.first.toUpperCase()),
      ),
      title: Text(name),
      subtitle: email == null && !isMe
          ? null
          : Text([if (isMe) context.l10n.you, ?email].join(' · ')),
      trailing: Text(
        roleLabel(context.l10n, member.role),
        style: Theme.of(context).textTheme.labelMedium,
      ),
    );
  }
}
