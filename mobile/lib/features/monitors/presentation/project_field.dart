import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:material_ui/material_ui.dart';
import 'package:yuzuy/features/monitors/data/monitor_models.dart';
import 'package:yuzuy/features/monitors/presentation/create_project_dialog.dart';
import 'package:yuzuy/features/monitors/presentation/monitors_providers.dart';
import 'package:yuzuy/l10n/l10n.dart';

/// Chooses a project of the team, or creates one.
class ProjectField extends ConsumerWidget {
  const ProjectField({
    required this.teamId,
    required this.projectId,
    required this.onChanged,
    super.key,
  });

  final String teamId;
  final String? projectId;
  final ValueChanged<String?> onChanged;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final projects =
        ref.watch(projectsProvider(teamId)).value ?? const <Project>[];
    final known = projects.any((p) => p.projectId == projectId);
    final l10n = context.l10n;
    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        DropdownButtonFormField<String?>(
          key: ValueKey('project-${projects.length}-$projectId'),
          initialValue: projectId,
          isExpanded: true,
          decoration: InputDecoration(labelText: l10n.project),
          items: [
            DropdownMenuItem(child: Text(l10n.noProject)),
            for (final project in projects)
              DropdownMenuItem(
                value: project.projectId,
                child: Text(project.name),
              ),
            // Keeps the current value while the projects load.
            if (projectId != null && !known)
              DropdownMenuItem(
                value: projectId,
                child: Text(l10n.currentProject),
              ),
          ],
          onChanged: onChanged,
        ),
        TextButton.icon(
          onPressed: () async {
            final project = await showCreateProjectDialog(context, teamId);
            if (project != null && context.mounted) {
              onChanged(project.projectId);
            }
          },
          icon: const Icon(Icons.create_new_folder_outlined),
          label: Text(l10n.newProject),
        ),
      ],
    );
  }
}
