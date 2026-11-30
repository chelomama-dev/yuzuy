/// App-wide dependencies.
library;

import 'package:flutter/foundation.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:yuzuy/core/api/api_client.dart';
import 'package:yuzuy/core/auth/authenticator.dart';
import 'package:yuzuy/core/config/app_config.dart';

/// Overridden at startup with the `--dart-define` values.
final appConfigProvider = Provider<AppConfig>(
  (ref) => throw UnimplementedError('appConfigProvider must be overridden'),
);

final clockProvider = Provider<DateTime Function()>((ref) => DateTime.now);

final authenticatorProvider = Provider<Authenticator>((ref) {
  // The development identity must never travel in a release build.
  if (kReleaseMode) return const AnonymousAuthenticator();
  final config = ref.watch(appConfigProvider);
  return DevHeaderAuthenticator(
    userId: config.devUserId,
    email: config.devUserEmail,
    name: config.devUserName,
  );
});

final apiClientProvider = Provider<ApiClient>(
  (ref) => ApiClient(
    createDio(ref.watch(appConfigProvider), ref.watch(authenticatorProvider)),
  ),
);

/// Artificial delay of the demo repositories, so loading states are visible.
const demoLatency = Duration(milliseconds: 300);
