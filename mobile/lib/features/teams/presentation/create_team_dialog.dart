import 'package:material_ui/material_ui.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:yuzuy/core/widgets/state_views.dart';
import 'package:yuzuy/features/teams/presentation/teams_providers.dart';
import 'package:yuzuy/l10n/l10n.dart';

Future<void> showCreateTeamDialog(BuildContext context) => showDialog<void>(
  context: context,
  builder: (context) => const _CreateTeamDialog(),
);

class _CreateTeamDialog extends ConsumerStatefulWidget {
  const _CreateTeamDialog();

  @override
  ConsumerState<_CreateTeamDialog> createState() => _CreateTeamDialogState();
}

class _CreateTeamDialogState extends ConsumerState<_CreateTeamDialog> {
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
      await ref.read(meProvider.notifier).createTeam(_name.text.trim());
      if (mounted) Navigator.of(context).pop();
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
    title: Text(context.l10n.newTeam),
    content: Form(
      key: _formKey,
      child: TextFormField(
        controller: _name,
        autofocus: true,
        maxLength: 80,
        textCapitalization: TextCapitalization.sentences,
        decoration: InputDecoration(
          labelText: context.l10n.teamName,
          errorText: _error,
          errorMaxLines: 3,
        ),
        validator: (value) =>
            (value ?? '').trim().isEmpty ? context.l10n.nameRequired : null,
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
