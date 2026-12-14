import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:shared_preferences/shared_preferences.dart';

/// Small key/value store for preferences that only live on this device
/// (theme, the local copy of the language). Reads are synchronous so the
/// first frame already uses them.
abstract interface class LocalPreferences {
  String? getString(String key);

  Future<void> setString(String key, String value);

  Future<void> remove(String key);
}

/// Keeps values in memory only. Used by tests and as the default until
/// `main` overrides [localPreferencesProvider] with the device store.
class InMemoryLocalPreferences implements LocalPreferences {
  InMemoryLocalPreferences([Map<String, String>? values])
    : _values = {...?values};

  final Map<String, String> _values;

  @override
  String? getString(String key) => _values[key];

  @override
  Future<void> setString(String key, String value) async {
    _values[key] = value;
  }

  @override
  Future<void> remove(String key) async {
    _values.remove(key);
  }
}

/// Backed by `shared_preferences` (SharedPreferences on Android,
/// NSUserDefaults on iOS).
class SharedLocalPreferences implements LocalPreferences {
  SharedLocalPreferences._(this._prefs);

  static const keys = {themeModeKey, languageKey};

  final SharedPreferencesWithCache _prefs;

  static Future<SharedLocalPreferences> load() async {
    final prefs = await SharedPreferencesWithCache.create(
      cacheOptions: const SharedPreferencesWithCacheOptions(allowList: keys),
    );
    return SharedLocalPreferences._(prefs);
  }

  @override
  String? getString(String key) => _prefs.getString(key);

  @override
  Future<void> setString(String key, String value) =>
      _prefs.setString(key, value);

  @override
  Future<void> remove(String key) => _prefs.remove(key);
}

/// Same keys as the web app (`localStorage`).
const themeModeKey = 'yuzuy.theme';

/// Local copy of the profile language, so the first frame already uses it.
const languageKey = 'yuzuy.language';

final localPreferencesProvider = Provider<LocalPreferences>(
  (ref) => InMemoryLocalPreferences(),
);
