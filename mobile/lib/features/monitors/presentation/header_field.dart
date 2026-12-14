import 'package:material_ui/material_ui.dart';
import 'package:yuzuy/app/theme.dart';
import 'package:yuzuy/features/monitors/presentation/monitor_validators.dart';
import 'package:yuzuy/l10n/l10n.dart';

/// The editable state of one request header.
class HeaderForm {
  HeaderForm({String name = '', String value = ''})
    : name = TextEditingController(text: name),
      value = TextEditingController(text: value);

  final TextEditingController name;
  final TextEditingController value;

  /// Set once the user toggles the visibility by hand.
  bool? obscured;

  bool get isObscured => obscured ?? isSensitiveHeader(name.text);

  void dispose() {
    name.dispose();
    value.dispose();
  }
}

class HeaderField extends StatelessWidget {
  const HeaderField({
    required this.index,
    required this.header,
    required this.otherNames,
    required this.onChanged,
    required this.onRemove,
    super.key,
  });

  final int index;
  final HeaderForm header;

  /// Names of the other headers, to detect repetitions.
  final Iterable<String> Function() otherNames;
  final VoidCallback onChanged;
  final VoidCallback onRemove;

  @override
  Widget build(BuildContext context) {
    final mono = AppTheme.mono(Theme.of(context).textTheme.bodyMedium);
    return Row(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Expanded(
          child: Column(
            spacing: 8,
            children: [
              TextFormField(
                key: Key('header-name-$index'),
                controller: header.name,
                autocorrect: false,
                style: mono,
                decoration: InputDecoration(labelText: context.l10n.header),
                onChanged: (_) => onChanged(),
                validator: (value) =>
                    validateHeaderName(context.l10n, value, otherNames()),
              ),
              TextFormField(
                key: Key('header-value-$index'),
                controller: header.value,
                autocorrect: false,
                enableSuggestions: false,
                obscureText: header.isObscured,
                style: mono,
                decoration: InputDecoration(
                  labelText: context.l10n.headerValue,
                  suffixIcon: IconButton(
                    tooltip: header.isObscured
                        ? context.l10n.showValue
                        : context.l10n.hideValue,
                    onPressed: () {
                      header.obscured = !header.isObscured;
                      onChanged();
                    },
                    icon: Icon(
                      header.isObscured
                          ? Icons.visibility
                          : Icons.visibility_off,
                    ),
                  ),
                ),
              ),
            ],
          ),
        ),
        IconButton(
          tooltip: context.l10n.removeHeader,
          onPressed: onRemove,
          icon: const Icon(Icons.close),
        ),
      ],
    );
  }
}
