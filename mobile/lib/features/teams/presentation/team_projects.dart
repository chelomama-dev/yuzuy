import 'package:material_ui/material_ui.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:yuzuy/core/widgets/state_views.dart';
import 'package:yuzuy/features/monitors/data/monitor_models.dart';
import 'package:yuzuy/features/monitors/presentation/create_project_dialog.dart';
import 'package:yuzuy/features/monitors/presentation/monitors_providers.dart';
import 'package:yuzuy/l10n/l10n.dart';

String _contents(AppLocalizations l10n, Project project) => [
  l10n.monitorCount(project.monitorCount),
  if (project.heartbeatCount > 0) l10n.heartbeatCount(project.heartbeatCount),
].join(' · ');

/// The projects of a team, to create or delete them.
class TeamProjects extends ConsumerWidget {
  const TeamProjects({required this.teamId, super.key});

  final String teamId;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final provider = projectsProvider(teamId);
    final projects = ref.watch(provider);
    final create = Align(
      alignment: Alignment.centerLeft,
      child: TextButton.icon(
        onPressed: () => showCreateProjectDialog(context, teamId),
        icon: const Icon(Icons.add),
        label: Text(context.l10n.newProject),
      ),
    );

    return switch (projects) {
      AsyncValue(:final value?) => Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          if (value.isEmpty)
            Text(context.l10n.projectsHint)
          else
            Card(
              child: Column(
                children: [
                  for (final project in value)
                    _ProjectTile(teamId: teamId, project: project),
                ],
              ),
            ),
          create,
        ],
      ),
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

class _ProjectTile extends ConsumerStatefulWidget {
  const _ProjectTile({required this.teamId, required this.project});

  final String teamId;
  final Project project;

  @override
  ConsumerState<_ProjectTile> createState() => _ProjectTileState();
}

class _ProjectTileState extends ConsumerState<_ProjectTile> {
  var _deleting = false;

  Future<void> _delete() async {
    final project = widget.project;
    final confirmed = await showDialog<bool>(
      context: context,
      builder: (context) => AlertDialog(
        title: Text(context.l10n.deleteNamedTitle(project.name)),
        content: Text(
          project.monitorCount + project.heartbeatCount == 0
              ? context.l10n.projectHasNoMonitors
              : context.l10n.projectMonitorsStay(
                  project.monitorCount + project.heartbeatCount,
                ),
        ),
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

    setState(() => _deleting = true);
    try {
      await ref
          .read(projectActionsProvider)
          .delete(widget.teamId, project.projectId);
    } on Object catch (error) {
      if (!mounted) return;
      setState(() => _deleting = false);
      showMessage(context, errorMessage(context.l10n, error));
    }
  }

  @override
  Widget build(BuildContext context) => ListTile(
    key: Key('project-tile-${widget.project.name}'),
    leading: const Icon(Icons.folder_outlined),
    title: Text(widget.project.name),
    subtitle: Text(_contents(context.l10n, widget.project)),
    trailing: IconButton(
      tooltip: context.l10n.deleteProject,
      onPressed: _deleting ? null : _delete,
      icon: const Icon(Icons.delete_outline),
    ),
  );
}
