import 'package:material_ui/material_ui.dart';
import 'package:yuzuy/l10n/l10n.dart';

/// Whether the person wants to leave a form without saving it.
Future<bool> confirmDiscardChanges(BuildContext context) async =>
    await showDialog<bool>(
      context: context,
      builder: (context) => AlertDialog(
        title: Text(context.l10n.discardChangesTitle),
        actions: [
          TextButton(
            onPressed: () => Navigator.of(context).pop(false),
            child: Text(context.l10n.keepEditing),
          ),
          TextButton(
            onPressed: () => Navigator.of(context).pop(true),
            child: Text(context.l10n.discard),
          ),
        ],
      ),
    ) ??
    false;
