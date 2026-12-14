import 'package:flutter/widgets.dart';
import 'package:yuzuy/l10n/app_localizations.dart';

/// The UI language for the demo repositories, which write their `409`/`429`
/// details in it as the API does with `Accept-Language`.
typedef DemoTexts = AppLocalizations Function();

AppLocalizations englishDemoTexts() =>
    lookupAppLocalizations(const Locale('en'));
