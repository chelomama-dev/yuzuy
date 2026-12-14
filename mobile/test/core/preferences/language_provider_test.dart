import 'package:flutter/widgets.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:yuzuy/core/preferences/language_provider.dart';
import 'package:yuzuy/core/preferences/local_preferences.dart';

void main() {
  ProviderContainer containerWith(
    LocalPreferences prefs, {
    Locale device = const Locale('en', 'US'),
  }) {
    final container = ProviderContainer(
      overrides: [
        localPreferencesProvider.overrideWithValue(prefs),
        deviceLocaleProvider.overrideWithValue(device),
      ],
    );
    addTearDown(container.dispose);
    return container;
  }

  test('follows the device language until one is chosen', () {
    expect(
      containerWith(
        InMemoryLocalPreferences(),
        device: const Locale('es', 'MX'),
      ).read(languageProvider),
      AppLanguage.es,
    );
    expect(
      containerWith(
        InMemoryLocalPreferences(),
        device: const Locale('fr', 'FR'),
      ).read(languageProvider),
      AppLanguage.en,
    );
  });

  test('the stored choice wins over the device language', () {
    final container = containerWith(
      InMemoryLocalPreferences({languageKey: 'es'}),
    );

    expect(container.read(languageProvider), AppLanguage.es);
    expect(container.read(appLocalizationsProvider).localeName, 'es');
  });

  test('ignores an unknown stored value', () {
    final container = containerWith(
      InMemoryLocalPreferences({languageKey: 'fr'}),
    );

    expect(container.read(languageProvider), AppLanguage.en);
  });

  test('selecting a language stores it', () async {
    final prefs = InMemoryLocalPreferences();
    final container = containerWith(prefs);

    await container.read(languageProvider.notifier).select(AppLanguage.es);

    expect(container.read(languageProvider), AppLanguage.es);
    expect(prefs.getString(languageKey), 'es');
  });
}
