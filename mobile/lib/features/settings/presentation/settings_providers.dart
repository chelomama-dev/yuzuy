import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:yuzuy/core/auth/auth_state.dart';
import 'package:yuzuy/core/preferences/language_provider.dart';
import 'package:yuzuy/core/providers.dart';
import 'package:yuzuy/features/settings/data/demo_me_repository.dart';
import 'package:yuzuy/features/settings/data/http_me_repository.dart';
import 'package:yuzuy/features/settings/data/me_repository.dart';
import 'package:yuzuy/features/teams/data/fake_teams_repository.dart';
import 'package:yuzuy/features/teams/data/team_models.dart';
import 'package:yuzuy/features/teams/presentation/teams_providers.dart';

final meRepositoryProvider = Provider<MeRepository>((ref) {
  if (ref.watch(appConfigProvider).demoMode) {
    final teams = ref.watch(teamsRepositoryProvider);
    return DemoMeRepository(
      teamsRepository: teams is FakeTeamsRepository ? teams : null,
      latency: demoLatency,
    );
  }
  return HttpMeRepository(ref.watch(apiClientProvider));
});

final settingsActionsProvider = Provider<SettingsActions>(SettingsActions.new);

class SettingsActions {
  SettingsActions(this._ref);

  final Ref _ref;

  Future<Me> savePreferences(MePreferencesPatch patch) async {
    final updated = await _ref.read(meRepositoryProvider).updateMe(patch);
    _ref.read(meProvider.notifier).applyProfile(updated);
    return updated;
  }

  /// Applied and kept on the device at once, then saved to the profile so
  /// push notifications and emails use it too. A failed save throws, but
  /// the app keeps the new language.
  Future<void> changeLanguage(AppLanguage language) async {
    await _ref.read(languageProvider.notifier).select(language);
    await savePreferences(MePreferencesPatch.only(language: language.name));
  }

  Future<void> deleteAccount() async {
    await _ref.read(meRepositoryProvider).deleteMe();
    await _ref.read(authStateProvider.notifier).signOut();
  }
}
