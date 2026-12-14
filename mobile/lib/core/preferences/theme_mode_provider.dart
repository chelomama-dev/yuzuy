import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:material_ui/material_ui.dart';
import 'package:yuzuy/core/preferences/local_preferences.dart';

/// Light, dark or following the system (the default, nothing stored).
final themeModeProvider = NotifierProvider<ThemeModeNotifier, ThemeMode>(
  ThemeModeNotifier.new,
);

class ThemeModeNotifier extends Notifier<ThemeMode> {
  @override
  ThemeMode build() =>
      switch (ref.watch(localPreferencesProvider).getString(themeModeKey)) {
        'light' => ThemeMode.light,
        'dark' => ThemeMode.dark,
        _ => ThemeMode.system,
      };

  Future<void> select(ThemeMode mode) async {
    state = mode;
    final prefs = ref.read(localPreferencesProvider);
    if (mode == ThemeMode.system) {
      await prefs.remove(themeModeKey);
    } else {
      await prefs.setString(themeModeKey, mode.name);
    }
  }
}
