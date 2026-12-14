/// App-wide dependencies.
library;

import 'package:flutter/foundation.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:yuzuy/core/api/api_client.dart';
import 'package:yuzuy/core/auth/auth_state.dart';
import 'package:yuzuy/core/auth/authenticator.dart';
import 'package:yuzuy/core/auth/entra_authenticator.dart';
import 'package:yuzuy/core/config/app_config.dart';
import 'package:yuzuy/core/preferences/language_provider.dart';
import 'package:yuzuy/core/push/push_service.dart';

/// Overridden at startup with the `--dart-define` values.
final appConfigProvider = Provider<AppConfig>(
  (ref) => throw UnimplementedError('appConfigProvider must be overridden'),
);

final clockProvider = Provider<DateTime Function()>((ref) => DateTime.now);

final authenticatorProvider = Provider<Authenticator>((ref) {
  final config = ref.watch(appConfigProvider);
  return _buildAuthenticator(config, ref.watch(clockProvider));
});

Authenticator _buildAuthenticator(AppConfig config, DateTime Function() clock) {
  if (!config.demoMode && config.hasEntraConfig) {
    return EntraAuthenticator(config: config, clock: clock);
  }
  // The development identity must never travel in a release build.
  if (kReleaseMode) return const AnonymousAuthenticator();
  return DevHeaderAuthenticator(
    userId: config.devUserId,
    email: config.devUserEmail,
    name: config.devUserName,
  );
}

final apiClientProvider = Provider<ApiClient>(
  (ref) => ApiClient(
    createDio(
      ref.watch(appConfigProvider),
      ref.watch(authenticatorProvider),
      onSessionExpired: () =>
          ref.read(authStateProvider.notifier).expireSession(),
      language: () => ref.read(languageProvider).name,
    ),
  ),
);

final pushServiceProvider = Provider<PushService>((ref) {
  final config = ref.watch(appConfigProvider);
  if (config.demoMode) return const NoopPushService();
  return FirebasePushService(apiClient: ref.watch(apiClientProvider));
});

/// Artificial delay of the demo repositories, so loading states are visible.
const demoLatency = Duration(milliseconds: 300);
