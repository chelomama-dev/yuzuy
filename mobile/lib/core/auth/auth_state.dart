import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:yuzuy/core/auth/authenticator.dart';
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
      // The registration call may have found the session expired.
      if (await authenticator.isSignedIn()) return AuthStatus.signedIn;
    }
    return AuthStatus.signedOut;
  }

  /// The session can't be renewed any more: back to sign-in, no browser trip.
  Future<void> expireSession() async {
    await ref.read(authenticatorProvider).clearSession();
    if (!ref.mounted || state.value == AuthStatus.signedOut) return;
    ref.read(sessionExpiredNoticeProvider.notifier).show();
    state = const AsyncData(AuthStatus.signedOut);
    ref.invalidate(meProvider);
    ref.invalidate(selectedTeamIdProvider);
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

  Future<bool> _onSignedIn() async {
    if (!ref.mounted) return false;
    ref.read(sessionExpiredNoticeProvider.notifier).dismiss();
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

/// Whether the last sign-out happened because the session expired, so the
/// sign-in screen can say why the user is back there.
class SessionExpiredNotice extends Notifier<bool> {
  @override
  bool build() => false;

  void show() => state = true;

  void dismiss() => state = false;
}

final sessionExpiredNoticeProvider =
    NotifierProvider<SessionExpiredNotice, bool>(SessionExpiredNotice.new);
