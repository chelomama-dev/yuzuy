import 'package:material_ui/material_ui.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:yuzuy/core/widgets/state_views.dart';
import 'package:yuzuy/features/monitors/data/monitor_models.dart';
import 'package:yuzuy/features/monitors/presentation/create_project_dialog.dart';
import 'package:yuzuy/features/monitors/presentation/monitors_providers.dart';

String monitorCountLabel(int count) =>
    count == 1 ? '1 monitor' : '$count monitores';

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
        label: const Text('Nuevo proyecto'),
      ),
    );

    return switch (projects) {
      AsyncValue(:final value?) => Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          if (value.isEmpty)
            const Text(
              'Agrupa los monitores por entorno o servicio, como '
              'Producción o Staging.',
            )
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
        title: Text('¿Eliminar «${project.name}»?'),
        content: Text(
          project.monitorCount == 0
              ? 'El proyecto no tiene monitores.'
              : 'Sus ${monitorCountLabel(project.monitorCount)} se quedan, '
                    'sin proyecto.',
        ),
        actions: [
          TextButton(
            onPressed: () => Navigator.of(context).pop(false),
            child: const Text('Cancelar'),
          ),
          TextButton(
            style: TextButton.styleFrom(
              foregroundColor: Theme.of(context).colorScheme.error,
            ),
            onPressed: () => Navigator.of(context).pop(true),
            child: const Text('Eliminar'),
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
      showMessage(context, errorMessage(error));
    }
  }

  @override
  Widget build(BuildContext context) => ListTile(
    key: Key('project-tile-${widget.project.name}'),
    leading: const Icon(Icons.folder_outlined),
    title: Text(widget.project.name),
    subtitle: Text(monitorCountLabel(widget.project.monitorCount)),
    trailing: IconButton(
      tooltip: 'Eliminar proyecto',
      onPressed: _deleting ? null : _delete,
      icon: const Icon(Icons.delete_outline),
    ),
  );
}
