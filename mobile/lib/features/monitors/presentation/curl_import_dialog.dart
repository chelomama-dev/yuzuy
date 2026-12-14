import 'package:material_ui/material_ui.dart';
import 'package:yuzuy/app/theme.dart';
import 'package:yuzuy/core/utils/curl_parser.dart';
import 'package:yuzuy/l10n/l10n.dart';

/// Asks for a cURL command; returns it parsed, or `null` if cancelled.
Future<CurlRequest?> showCurlImportDialog(BuildContext context) =>
    showDialog<CurlRequest>(
      context: context,
      builder: (context) => const _CurlImportDialog(),
    );

String curlWarningLabel(AppLocalizations l10n, CurlWarning warning) =>
    switch (warning) {
      CurlWarning.fileReference => l10n.curlWarningFile,
      CurlWarning.multipartUnsupported => l10n.curlWarningMultipart,
      CurlWarning.insecureIgnored => l10n.curlWarningInsecure,
      CurlWarning.unsupportedOption => l10n.curlWarningOption,
    };

String _curlErrorLabel(AppLocalizations l10n, CurlParseError error) =>
    switch (error) {
      CurlParseError.empty => l10n.curlErrorEmpty,
      CurlParseError.notCurl => l10n.curlErrorNotCurl,
      CurlParseError.missingUrl => l10n.curlErrorMissingUrl,
      CurlParseError.missingValue => l10n.curlErrorMissingValue,
      CurlParseError.unterminatedQuote => l10n.curlErrorQuote,
    };

class _CurlImportDialog extends StatefulWidget {
  const _CurlImportDialog();

  @override
  State<_CurlImportDialog> createState() => _CurlImportDialogState();
}

class _CurlImportDialogState extends State<_CurlImportDialog> {
  final _command = TextEditingController();
  String? _error;

  @override
  void dispose() {
    _command.dispose();
    super.dispose();
  }

  void _import() {
    try {
      Navigator.of(context).pop(const CurlParser().parse(_command.text));
    } on CurlParseException catch (e) {
      setState(() => _error = _curlErrorLabel(context.l10n, e.error));
    }
  }

  @override
  Widget build(BuildContext context) => AlertDialog(
    title: Text(context.l10n.pasteCurl),
    scrollable: true,
    content: SizedBox(
      width: double.maxFinite,
      child: TextField(
        key: const Key('curl-input'),
        controller: _command,
        autofocus: true,
        minLines: 5,
        maxLines: 10,
        autocorrect: false,
        enableSuggestions: false,
        style: AppTheme.mono(Theme.of(context).textTheme.bodySmall),
        decoration: InputDecoration(
          labelText: context.l10n.curlCommand,
          hintText: 'curl https://api.example.com/health',
          alignLabelWithHint: true,
          errorText: _error,
          errorMaxLines: 3,
        ),
      ),
    ),
    actions: [
      TextButton(
        onPressed: () => Navigator.of(context).pop(),
        child: Text(context.l10n.cancel),
      ),
      FilledButton(onPressed: _import, child: Text(context.l10n.import)),
    ],
  );
}
