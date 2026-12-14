import 'package:flutter/widgets.dart';
import 'package:yuzuy/l10n/app_localizations.dart';

export 'package:yuzuy/l10n/app_localizations.dart';

extension L10nContext on BuildContext {
  /// The UI texts in the app language (English or Spanish, ADR 0010).
  AppLocalizations get l10n => AppLocalizations.of(this);
}
