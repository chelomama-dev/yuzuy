import 'dart:async';
import 'dart:math';

import 'package:firebase_core/firebase_core.dart';
import 'package:firebase_messaging/firebase_messaging.dart';
import 'package:flutter/foundation.dart';
import 'package:flutter_secure_storage/flutter_secure_storage.dart';
import 'package:yuzuy/core/api/api_client.dart';

/// Manages Firebase Cloud Messaging registration against `/api/me/devices/{id}`.
abstract interface class PushService {
  Future<void> registerDevice();
  Future<void> unregisterDevice();
}

/// No-op implementation used in demo mode, tests, or builds without Firebase.
class NoopPushService implements PushService {
  const NoopPushService();

  @override
  Future<void> registerDevice() async {}

  @override
  Future<void> unregisterDevice() async {}
}

/// Registers this Android/iOS device with FCM and syncs its token to the API.
/// Never throws on missing `google-services.json` or offline errors.
class FirebasePushService implements PushService {
  FirebasePushService({
    required this.apiClient,
    FlutterSecureStorage? storage,
  }) : _storage = storage ?? const FlutterSecureStorage();

  static const _installationIdKey = 'yuzuy.push.installation_id';

  final ApiClient apiClient;
  final FlutterSecureStorage _storage;
  StreamSubscription<String>? _registeredSub;
  var _initialized = false;

  String? get _platform => switch (defaultTargetPlatform) {
    TargetPlatform.android => 'android',
    TargetPlatform.iOS => 'ios',
    _ => null,
  };

  @override
  Future<void> registerDevice() async {
    final platform = _platform;
    if (platform == null) return;

    try {
      if (!_initialized) {
        await Firebase.initializeApp().timeout(const Duration(seconds: 5));
        _initialized = true;
      }

      final messaging = FirebaseMessaging.instance;
      await messaging.requestPermission();

      await _registeredSub?.cancel();
      _registeredSub = messaging.onRegistered.listen((token) {
        if (token.isNotEmpty) {
          unawaited(_syncToken(platform, token));
        }
      });

      await messaging.register();
      await messaging.setAutoInitEnabled(true);
    } on Object catch (e) {
      debugPrint('FCM registration skipped: ${e.runtimeType}');
    }
  }

  @override
  Future<void> unregisterDevice() async {
    await _registeredSub?.cancel();
    _registeredSub = null;

    try {
      final installationId = await _storage.read(key: _installationIdKey);
      if (installationId != null && installationId.isNotEmpty) {
        await apiClient.delete('/api/me/devices/$installationId');
      }
      if (_initialized) {
        await FirebaseMessaging.instance.setAutoInitEnabled(false);
        await FirebaseMessaging.instance.unregister();
      }
    } on Object catch (e) {
      debugPrint('FCM unregistration skipped: ${e.runtimeType}');
    }
  }

  Future<void> _syncToken(String platform, String token) async {
    try {
      final installationId = await _getOrCreateInstallationId();
      await apiClient.put(
        '/api/me/devices/$installationId',
        body: {'platform': platform, 'pushToken': token},
      );
    } on Object catch (e) {
      debugPrint('FCM token upload skipped: ${e.runtimeType}');
    }
  }

  Future<String> _getOrCreateInstallationId() async {
    final existing = await _storage.read(key: _installationIdKey);
    if (existing != null && existing.isNotEmpty) return existing;
    final created = _randomUuidV4();
    await _storage.write(key: _installationIdKey, value: created);
    return created;
  }

  static String _randomUuidV4() {
    final rng = Random.secure();
    final bytes = List<int>.generate(16, (_) => rng.nextInt(256));
    bytes[6] = (bytes[6] & 0x0f) | 0x40;
    bytes[8] = (bytes[8] & 0x3f) | 0x80;
    final hex = bytes.map((b) => b.toRadixString(16).padLeft(2, '0')).join();
    return '${hex.substring(0, 8)}-${hex.substring(8, 12)}-'
        '${hex.substring(12, 16)}-${hex.substring(16, 20)}-'
        '${hex.substring(20, 32)}';
  }
}
