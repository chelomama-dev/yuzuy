import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_timezone/flutter_timezone.dart';
import 'package:yuzuy/core/preferences/language_provider.dart';
import 'package:yuzuy/features/settings/data/me_repository.dart';
import 'package:yuzuy/features/settings/presentation/settings_providers.dart';
import 'package:yuzuy/features/teams/data/team_models.dart';
import 'package:yuzuy/features/teams/presentation/teams_providers.dart';

/// The device IANA time zone, or null when the platform can't tell.
final deviceTimeZoneProvider = Provider<Future<String?> Function()>(
  (ref) => () async {
    try {
      return (await FlutterTimezone.getLocalTimezone()).identifier;
    } on Object {
      return null;
    }
  },
);

/// Keeps the profile and this device in step once per signed-in user
/// (ADR 0010):
/// - a profile language wins over the device one and is kept locally;
/// - a profile without a language gets this device's one;
/// - a time zone never chosen (`UTC` by default) becomes the device one.
///
/// Watched by the dashboard, which is under every signed-in screen.
final profileSyncProvider = Provider<void>((ref) {
  final synced = <String>{};
  ref.listen<AsyncValue<Me>>(meProvider, (_, next) {
    final me = next.value;
    if (me == null || !synced.add(me.userId)) return;
    _sync(ref, me);
  }, fireImmediately: true);
});

Future<void> _sync(Ref ref, Me me) async {
  final profileLanguage = AppLanguage.tryParse(me.language);
  if (profileLanguage != null &&
      profileLanguage != ref.read(languageProvider)) {
    await ref.read(languageProvider.notifier).select(profileLanguage);
  }

  final language = profileLanguage == null
      ? ref.read(languageProvider).name
      : null;
  final timeZone = me.timeZoneChosen
      ? null
      : await ref.read(deviceTimeZoneProvider)();
  if (language == null && timeZone == null) return;

  try {
    await ref
        .read(settingsActionsProvider)
        .savePreferences(
          MePreferencesPatch.only(language: language, timeZone: timeZone),
        );
  } on Object {
    // Tried again on the next start; nothing to show the user.
  }
}
