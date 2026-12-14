import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:yuzuy/core/preferences/local_preferences.dart';
import 'package:yuzuy/core/preferences/theme_mode_provider.dart';

void main() {
  ProviderContainer containerWith(LocalPreferences prefs) {
    final container = ProviderContainer(
      overrides: [localPreferencesProvider.overrideWithValue(prefs)],
    );
    addTearDown(container.dispose);
    return container;
  }

  test('follows the system when nothing is stored', () {
    final container = containerWith(InMemoryLocalPreferences());

    expect(container.read(themeModeProvider), ThemeMode.system);
  });

  test('reads the stored choice', () {
    final container = containerWith(
      InMemoryLocalPreferences({themeModeKey: 'dark'}),
    );

    expect(container.read(themeModeProvider), ThemeMode.dark);
  });

  test('ignores an unknown stored value', () {
    final container = containerWith(
      InMemoryLocalPreferences({themeModeKey: 'sepia'}),
    );

    expect(container.read(themeModeProvider), ThemeMode.system);
  });

  test('stores light and dark, and forgets the choice for system', () async {
    final prefs = InMemoryLocalPreferences();
    final container = containerWith(prefs);
    final notifier = container.read(themeModeProvider.notifier);

    await notifier.select(ThemeMode.light);
    expect(container.read(themeModeProvider), ThemeMode.light);
    expect(prefs.getString(themeModeKey), 'light');

    await notifier.select(ThemeMode.dark);
    expect(prefs.getString(themeModeKey), 'dark');

    await notifier.select(ThemeMode.system);
    expect(container.read(themeModeProvider), ThemeMode.system);
    expect(prefs.getString(themeModeKey), isNull);
  });
}
