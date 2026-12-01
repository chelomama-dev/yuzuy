import 'package:material_ui/material_ui.dart';
import 'package:yuzuy/app/theme.dart';
import 'package:yuzuy/core/utils/curl_parser.dart';

/// Asks for a cURL command; returns it parsed, or `null` if cancelled.
Future<CurlRequest?> showCurlImportDialog(BuildContext context) =>
    showDialog<CurlRequest>(
      context: context,
      builder: (context) => const _CurlImportDialog(),
    );

String curlWarningLabel(CurlWarning warning) => switch (warning) {
  CurlWarning.fileReference => 'No se pueden leer archivos locales (@archivo).',
  CurlWarning.multipartUnsupported => 'No se admiten formularios multipart.',
  CurlWarning.insecureIgnored => 'Se validará el certificado: -k no se aplica.',
  CurlWarning.unsupportedOption => 'Algunas opciones de curl se han ignorado.',
};

String _curlErrorLabel(CurlParseError error) => switch (error) {
  CurlParseError.empty => 'Pega un comando cURL.',
  CurlParseError.notCurl => 'El comando debe empezar por «curl».',
  CurlParseError.missingUrl => 'No hay ninguna URL en el comando.',
  CurlParseError.missingValue => 'Falta el valor de una opción.',
  CurlParseError.unterminatedQuote => 'Faltan las comillas de cierre.',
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
      setState(() => _error = _curlErrorLabel(e.error));
    }
  }

  @override
  Widget build(BuildContext context) => AlertDialog(
    title: const Text('Pegar cURL'),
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
          labelText: 'Comando cURL',
          hintText: 'curl https://api.ejemplo.com/health',
          alignLabelWithHint: true,
          errorText: _error,
          errorMaxLines: 3,
        ),
      ),
    ),
    actions: [
      TextButton(
        onPressed: () => Navigator.of(context).pop(),
        child: const Text('Cancelar'),
      ),
      FilledButton(onPressed: _import, child: const Text('Importar')),
    ],
  );
}
