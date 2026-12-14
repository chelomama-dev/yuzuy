import 'package:flutter/widgets.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:yuzuy/core/preferences/local_preferences.dart';
import 'package:yuzuy/l10n/app_localizations.dart';

/// The UI languages (ADR 0010). The code is what the API stores.
enum AppLanguage {
  en,
  es;

  Locale get locale => Locale(name);

  static AppLanguage? tryParse(String? code) => switch (code?.toLowerCase()) {
    'en' => AppLanguage.en,
    'es' => AppLanguage.es,
    _ => null,
  };

  /// Spanish for any Spanish locale, English for everything else.
  static AppLanguage fromLocale(Locale locale) =>
      locale.languageCode == 'es' ? AppLanguage.es : AppLanguage.en;
}

/// The device language, read once at start-up.
final deviceLocaleProvider = Provider<Locale>(
  (ref) => WidgetsBinding.instance.platformDispatcher.locale,
);

/// The chosen language, kept on the device (and in the profile), or the
/// device language until one is chosen.
final languageProvider = NotifierProvider<LanguageNotifier, AppLanguage>(
  LanguageNotifier.new,
);

class LanguageNotifier extends Notifier<AppLanguage> {
  @override
  AppLanguage build() =>
      AppLanguage.tryParse(
        ref.watch(localPreferencesProvider).getString(languageKey),
      ) ??
      AppLanguage.fromLocale(ref.watch(deviceLocaleProvider));

  Future<void> select(AppLanguage language) async {
    state = language;
    await ref
        .read(localPreferencesProvider)
        .setString(languageKey, language.name);
  }
}

/// UI texts for code without a `BuildContext` (services, notifiers).
final appLocalizationsProvider = Provider<AppLocalizations>(
  (ref) => lookupAppLocalizations(ref.watch(languageProvider).locale),
);
