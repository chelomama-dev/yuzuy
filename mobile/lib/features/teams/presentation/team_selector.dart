import 'package:material_ui/material_ui.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';
import 'package:yuzuy/core/routing/routes.dart';
import 'package:yuzuy/features/teams/data/team_models.dart';
import 'package:yuzuy/features/teams/presentation/create_team_dialog.dart';
import 'package:yuzuy/features/teams/presentation/team_labels.dart';
import 'package:yuzuy/features/teams/presentation/teams_providers.dart';
import 'package:yuzuy/l10n/l10n.dart';

/// The current team, as an app bar title that opens the team list.
class TeamSelectorButton extends ConsumerWidget {
  const TeamSelectorButton({required this.team, super.key});

  final TeamSummary team;

  Future<void> _open(BuildContext context) async {
    final action = await showModalBottomSheet<_SheetAction>(
      context: context,
      showDragHandle: true,
      isScrollControlled: true,
      useSafeArea: true,
      builder: (context) => const _TeamSheet(),
    );
    if (!context.mounted) return;
    switch (action) {
      case _SheetAction.create:
        await showCreateTeamDialog(context);
      case _SheetAction.manage:
        await context.push(Routes.teams);
      case null:
    }
  }

  @override
  Widget build(BuildContext context, WidgetRef ref) => Tooltip(
    message: context.l10n.switchTeam,
    child: TextButton(
      key: const Key('team-selector'),
      style: TextButton.styleFrom(
        foregroundColor: Theme.of(context).colorScheme.onSurface,
        minimumSize: const Size(48, 48),
      ),
      onPressed: () => _open(context),
      child: Row(
        mainAxisSize: MainAxisSize.min,
        children: [
          Flexible(
            child: Text(
              team.name,
              maxLines: 1,
              overflow: TextOverflow.ellipsis,
              style: Theme.of(context).textTheme.titleLarge,
            ),
          ),
          const Icon(Icons.arrow_drop_down),
        ],
      ),
    ),
  );
}

enum _SheetAction { create, manage }

class _TeamSheet extends ConsumerWidget {
  const _TeamSheet();

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final teams = ref.watch(meProvider).value?.teams ?? const <TeamSummary>[];
    final active = ref.watch(activeTeamProvider);

    return SafeArea(
      child: ListView(
        shrinkWrap: true,
        children: [
          for (final team in teams)
            ListTile(
              title: Text(team.name),
              subtitle: Text(
                '${roleLabel(context.l10n, team.role)} · '
                '${memberCountLabel(context.l10n, team.memberCount)}',
              ),
              selected: team.teamId == active?.teamId,
              trailing: team.teamId == active?.teamId
                  ? const Icon(Icons.check)
                  : null,
              onTap: () {
                ref.read(selectedTeamIdProvider.notifier).select(team.teamId);
                Navigator.of(context).pop();
              },
            ),
          const Divider(),
          ListTile(
            leading: const Icon(Icons.group_add),
            title: Text(context.l10n.createTeam),
            onTap: () => Navigator.of(context).pop(_SheetAction.create),
          ),
          ListTile(
            leading: const Icon(Icons.manage_accounts),
            title: Text(context.l10n.manageTeams),
            onTap: () => Navigator.of(context).pop(_SheetAction.manage),
          ),
        ],
      ),
    );
  }
}
