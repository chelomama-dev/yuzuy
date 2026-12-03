import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:yuzuy/core/auth/authenticator.dart';
import 'package:yuzuy/core/auth/reviewer_authenticator.dart';
import 'package:yuzuy/core/providers.dart';
import 'package:yuzuy/features/teams/presentation/teams_providers.dart';

enum AuthStatus { checking, signedOut, signedIn }

class AuthController extends AsyncNotifier<AuthStatus> {
  @override
  Future<AuthStatus> build() async {
    final config = ref.watch(appConfigProvider);
    if (config.demoMode) return AuthStatus.signedIn;

    final authenticator = ref.watch(authenticatorProvider);
    final signedIn = await authenticator.isSignedIn();
    if (signedIn) {
      // Best-effort FCM registration; never blocks startup.
      final push = ref.read(pushServiceProvider);
      await push.registerDevice();
      return AuthStatus.signedIn;
    }
    return AuthStatus.signedOut;
  }

  /// Runs interactive sign-in. Returns `false` if the user cancelled.
  Future<bool> signIn() async {
    try {
      await ref.read(authenticatorProvider).signIn();
    } on AuthCancelledException {
      return false;
    }
    return _onSignedIn();
  }

  /// Signs in the store-review account with email + password (ADR 0005).
  /// Throws [AuthException] with a Spanish message on failure.
  Future<bool> signInAsReviewer(String email, String password) async {
    if (ref.read(authenticatorProvider) case final ReviewerSignIn reviewer) {
      await reviewer.signInAsReviewer(email, password);
    } else {
      throw const AuthException('El acceso para revisores no está disponible.');
    }
    return _onSignedIn();
  }

  Future<bool> _onSignedIn() async {
    if (!ref.mounted) return false;
    state = const AsyncData(AuthStatus.signedIn);
    ref.invalidate(meProvider);
    await ref.read(pushServiceProvider).registerDevice();
    return true;
  }

  Future<void> signOut() async {
    await ref.read(pushServiceProvider).unregisterDevice();
    await ref.read(authenticatorProvider).signOut();
    if (!ref.mounted) return;
    state = const AsyncData(AuthStatus.signedOut);
    ref.invalidate(meProvider);
    ref.invalidate(selectedTeamIdProvider);
  }
}

final authStateProvider = AsyncNotifierProvider<AuthController, AuthStatus>(
  AuthController.new,
);
