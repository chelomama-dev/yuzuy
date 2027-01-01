import 'package:flutter/services.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';
import 'package:yuzuy/app/theme.dart';
import 'package:yuzuy/core/api/api_exception.dart';
import 'package:yuzuy/core/preferences/language_provider.dart';
import 'package:yuzuy/core/widgets/discard_changes_dialog.dart';
import 'package:yuzuy/core/widgets/state_views.dart';
import 'package:yuzuy/features/alert_channels/data/alert_channel_models.dart';
import 'package:yuzuy/features/alert_channels/presentation/alert_channel_labels.dart';
import 'package:yuzuy/features/alert_channels/presentation/alert_channels_providers.dart';
import 'package:yuzuy/l10n/l10n.dart';

/// Adds an alert channel. It can't be edited later: the URL is never shown
/// again, so changing it means adding another channel.
class AlertChannelFormScreen extends ConsumerStatefulWidget {
  const AlertChannelFormScreen({required this.teamId, super.key});

  final String teamId;

  @override
  ConsumerState<AlertChannelFormScreen> createState() =>
      _AlertChannelFormScreenState();
}

class _AlertChannelFormScreenState
    extends ConsumerState<AlertChannelFormScreen> {
  final _formKey = GlobalKey<FormState>();
  final _name = TextEditingController();
  final _url = TextEditingController();
  var _kind = AlertChannelKind.discord;
  late AppLanguage _language = ref.read(languageProvider);
  var _dirty = false;
  var _saving = false;

  @override
  void dispose() {
    _name.dispose();
    _url.dispose();
    super.dispose();
  }

  String _invalidUrl(AppLocalizations l10n) => switch (_kind) {
    AlertChannelKind.discord => l10n.channelUrlInvalidDiscord,
    AlertChannelKind.slack => l10n.channelUrlInvalidSlack,
    _ => l10n.channelUrlInvalidWebhook,
  };

  /// Catches the usual mistakes; the API has the exact rules of each kind.
  String? _validateUrl(AppLocalizations l10n, String? value) {
    final text = (value ?? '').trim();
    if (text.isEmpty) return l10n.urlRequired;
    final uri = Uri.tryParse(text);
    return uri == null || uri.scheme != 'https' || uri.host.isEmpty
        ? _invalidUrl(l10n)
        : null;
  }

  String? _validateName(AppLocalizations l10n, String? value) {
    final name = (value ?? '').trim();
    if (name.isEmpty) return l10n.nameRequired;
    return name.length > 80 ? l10n.maxChars(80) : null;
  }

  Future<void> _save() async {
    if (!_formKey.currentState!.validate()) return;
    setState(() => _saving = true);
    try {
      final created = await ref
          .read(alertChannelActionsProvider)
          .create(
            widget.teamId,
            AlertChannelDraft(
              kind: _kind,
              name: _name.text.trim(),
              url: _url.text.trim(),
              language: _language,
            ),
          );
      if (!mounted) return;
      if (created.signingSecret case final secret?) {
        await _showSecret(context, created.channel.name, secret);
      }
      // Pop ignores the unsaved changes guard.
      if (mounted) context.pop();
    } on Object catch (error) {
      if (!mounted) return;
      setState(() => _saving = false);
      final l10n = context.l10n;
      final wrongUrl =
          error is ApiException &&
          error.statusCode == 400 &&
          error.errors.containsKey('url');
      showMessage(
        context,
        wrongUrl ? _invalidUrl(l10n) : errorMessage(l10n, error),
      );
    }
  }

  Future<void> _confirmDiscard() async {
    // It is being created: leaving now could lose the signing secret.
    if (_saving) return;
    final discard = await confirmDiscardChanges(context);
    if (discard && mounted) context.pop();
  }

  @override
  Widget build(BuildContext context) {
    final l10n = context.l10n;
    final muted = Theme.of(context).textTheme.bodySmall
        ?.copyWith(color: Theme.of(context).colorScheme.onSurfaceVariant);

    return PopScope(
      canPop: !_dirty,
      onPopInvokedWithResult: (didPop, result) {
        if (!didPop) _confirmDiscard();
      },
      child: Scaffold(
        appBar: AppBar(title: Text(l10n.newChannel)),
        body: SafeArea(
          child: Form(
            key: _formKey,
            onChanged: () {
              if (!_dirty) setState(() => _dirty = true);
            },
            child: SingleChildScrollView(
              padding: const EdgeInsets.fromLTRB(16, 8, 16, 32),
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.stretch,
                children: [
                  DropdownButtonFormField<AlertChannelKind>(
                    key: const Key('field-kind'),
                    initialValue: _kind,
                    isExpanded: true,
                    decoration: InputDecoration(labelText: l10n.channelKind),
                    items: [
                      for (final kind in AlertChannelKind.creatable)
                        DropdownMenuItem(
                          value: kind,
                          child: Text(channelKindLabel(kind)),
                        ),
                    ],
                    onChanged: (kind) => setState(() => _kind = kind!),
                  ),
                  const SizedBox(height: 12),
                  TextFormField(
                    key: const Key('field-name'),
                    controller: _name,
                    decoration: InputDecoration(
                      labelText: l10n.name,
                      hintText: l10n.channelNameHint,
                    ),
                    validator: (value) => _validateName(l10n, value),
                  ),
                  const SizedBox(height: 12),
                  TextFormField(
                    key: const Key('field-url'),
                    controller: _url,
                    keyboardType: TextInputType.url,
                    // The URL is a credential: the keyboard must not learn it.
                    autocorrect: false,
                    enableSuggestions: false,
                    enableIMEPersonalizedLearning: false,
                    decoration: InputDecoration(
                      labelText: l10n.channelUrl,
                      hintText: switch (_kind) {
                        AlertChannelKind.discord =>
                          'https://discord.com/api/webhooks/…',
                        AlertChannelKind.slack =>
                          'https://hooks.slack.com/services/…',
                        _ => 'https://example.com/yuzuy',
                      },
                      errorMaxLines: 3,
                    ),
                    validator: (value) => _validateUrl(l10n, value),
                  ),
                  const SizedBox(height: 4),
                  Text(switch (_kind) {
                    AlertChannelKind.discord => l10n.channelUrlHintDiscord,
                    AlertChannelKind.slack => l10n.channelUrlHintSlack,
                    _ => l10n.channelUrlHintWebhook,
                  }, style: muted),
                  const SizedBox(height: 4),
                  Text(l10n.channelUrlSecret, style: muted),
                  const SizedBox(height: 16),
                  DropdownButtonFormField<AppLanguage>(
                    key: const Key('field-language'),
                    initialValue: _language,
                    isExpanded: true,
                    decoration: InputDecoration(
                      labelText: l10n.channelLanguage,
                    ),
                    items: const [
                      DropdownMenuItem(
                        value: AppLanguage.en,
                        child: Text('English'),
                      ),
                      DropdownMenuItem(
                        value: AppLanguage.es,
                        child: Text('Español'),
                      ),
                    ],
                    onChanged: (value) => _language = value!,
                  ),
                  const SizedBox(height: 32),
                  FilledButton(
                    onPressed: _saving ? null : _save,
                    child: Text(l10n.addChannel),
                  ),
                ],
              ),
            ),
          ),
        ),
      ),
    );
  }
}

/// Only closes with its button: the secret can't be read again.
Future<void> _showSecret(BuildContext context, String name, String secret) =>
    showDialog<void>(
      context: context,
      barrierDismissible: false,
      builder: (context) => PopScope(
        canPop: false,
        child: AlertDialog(
          scrollable: true,
          title: Text(context.l10n.signingSecretTitle(name)),
          content: Column(
            mainAxisSize: MainAxisSize.min,
            crossAxisAlignment: CrossAxisAlignment.start,
            spacing: 12,
            children: [
              Text(context.l10n.signingSecretHint),
              SelectableText(
                secret,
                style: AppTheme.mono(Theme.of(context).textTheme.bodyMedium),
              ),
              TextButton.icon(
                onPressed: () async {
                  await Clipboard.setData(ClipboardData(text: secret));
                  if (context.mounted) {
                    showMessage(context, context.l10n.copied);
                  }
                },
                icon: const Icon(Icons.copy),
                label: Text(context.l10n.copySecret),
              ),
            ],
          ),
          actions: [
            FilledButton(
              onPressed: () => Navigator.of(context).pop(),
              child: Text(context.l10n.signingSecretSaved),
            ),
          ],
        ),
      ),
    );
