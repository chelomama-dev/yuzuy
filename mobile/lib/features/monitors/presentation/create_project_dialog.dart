import 'package:material_ui/material_ui.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:yuzuy/core/widgets/state_views.dart';
import 'package:yuzuy/features/monitors/data/monitor_models.dart';
import 'package:yuzuy/features/monitors/presentation/monitors_providers.dart';
import 'package:yuzuy/l10n/l10n.dart';

/// Returns the new project, or `null` when the user cancels.
Future<Project?> showCreateProjectDialog(BuildContext context, String teamId) =>
    showDialog<Project>(
      context: context,
      builder: (context) => _CreateProjectDialog(teamId: teamId),
    );

class _CreateProjectDialog extends ConsumerStatefulWidget {
  const _CreateProjectDialog({required this.teamId});

  final String teamId;

  @override
  ConsumerState<_CreateProjectDialog> createState() =>
      _CreateProjectDialogState();
}

class _CreateProjectDialogState extends ConsumerState<_CreateProjectDialog> {
  final _formKey = GlobalKey<FormState>();
  final _name = TextEditingController();
  var _saving = false;
  String? _error;

  @override
  void dispose() {
    _name.dispose();
    super.dispose();
  }

  Future<void> _create() async {
    if (_saving || !_formKey.currentState!.validate()) return;
    setState(() {
      _saving = true;
      _error = null;
    });
    try {
      final project = await ref
          .read(projectActionsProvider)
          .create(widget.teamId, _name.text);
      if (mounted) Navigator.of(context).pop(project);
    } on Object catch (error) {
      if (!mounted) return;
      setState(() {
        _saving = false;
        _error = errorMessage(context.l10n, error);
      });
    }
  }

  @override
  Widget build(BuildContext context) => AlertDialog(
    title: Text(context.l10n.newProject),
    content: Form(
      key: _formKey,
      child: TextFormField(
        key: const Key('project-name'),
        controller: _name,
        autofocus: true,
        maxLength: 80,
        textCapitalization: TextCapitalization.sentences,
        decoration: InputDecoration(
          labelText: context.l10n.projectName,
          hintText: context.l10n.projectNameHint,
          errorText: _error,
          errorMaxLines: 3,
        ),
        validator: (value) =>
            (value ?? '').trim().isEmpty ? context.l10n.nameRequired : null,
        onChanged: (_) {
          if (_error != null) setState(() => _error = null);
        },
        onFieldSubmitted: (_) => _create(),
      ),
    ),
    actions: [
      TextButton(
        onPressed: _saving ? null : () => Navigator.of(context).pop(),
        child: Text(context.l10n.cancel),
      ),
      FilledButton(
        onPressed: _saving ? null : _create,
        child: Text(context.l10n.create),
      ),
    ],
  );
}
