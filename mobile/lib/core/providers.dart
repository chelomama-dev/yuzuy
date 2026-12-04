/// App-wide dependencies.
library;

import 'package:dio/dio.dart';
import 'package:flutter/foundation.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:yuzuy/core/api/api_client.dart';
import 'package:yuzuy/core/auth/authenticator.dart';
import 'package:yuzuy/core/auth/entra_authenticator.dart';
import 'package:yuzuy/core/auth/reviewer_authenticator.dart';
import 'package:yuzuy/core/config/app_config.dart';
import 'package:yuzuy/core/push/push_service.dart';

/// Overridden at startup with the `--dart-define` values.
final appConfigProvider = Provider<AppConfig>(
  (ref) => throw UnimplementedError('appConfigProvider must be overridden'),
);

final clockProvider = Provider<DateTime Function()>((ref) => DateTime.now);

final authenticatorProvider = Provider<Authenticator>((ref) {
  final config = ref.watch(appConfigProvider);
  final primary = _primaryAuthenticator(config, ref.watch(clockProvider));
  if (config.demoMode) return primary;
  // Store reviewers sign in with their email only, without the email code.
  return ReviewerAwareAuthenticator(
    primary: primary,
    dio: Dio(
      BaseOptions(
        baseUrl: config.apiBaseUrl,
        connectTimeout: const Duration(seconds: 10),
        receiveTimeout: const Duration(seconds: 30),
      ),
    ),
    clock: ref.watch(clockProvider),
  );
});

Authenticator _primaryAuthenticator(
  AppConfig config,
  DateTime Function() clock,
) {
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
    createDio(ref.watch(appConfigProvider), ref.watch(authenticatorProvider)),
  ),
);

final pushServiceProvider = Provider<PushService>((ref) {
  final config = ref.watch(appConfigProvider);
  if (config.demoMode) return const NoopPushService();
  return FirebasePushService(apiClient: ref.watch(apiClientProvider));
});

/// Artificial delay of the demo repositories, so loading states are visible.
const demoLatency = Duration(milliseconds: 300);
