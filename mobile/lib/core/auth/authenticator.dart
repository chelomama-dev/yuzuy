/// Thrown when the user dismisses the interactive sign-in browser tab.
class AuthCancelledException implements Exception {
  const AuthCancelledException();
}

/// Thrown when the stored session can no longer be renewed (refresh token
/// expired or revoked): the user has to sign in again.
class SessionExpiredException implements Exception {
  const SessionExpiredException();
}

/// Thrown when interactive sign-in fails, or when renewing the session failed
/// for a transient reason (no network): the session is kept, so retrying works.
/// A failed sign-in or token renewal. [message] is for logs; the UI shows
/// its own translated text.
class AuthException implements Exception {
  const AuthException(this.message);

  final String message;

  @override
  String toString() => message;
}

/// Source of the credentials attached to every API request.
abstract interface class Authenticator {
  Future<bool> isSignedIn();
  Future<void> signIn();
  Future<void> signOut();

  /// Forgets the stored session without the browser round trip of [signOut].
  Future<void> clearSession();

  /// Headers for the next request, renewing the access token when it is about
  /// to expire. Throws [SessionExpiredException] or [AuthException].
  Future<Map<String, String>> authHeaders();

  /// Renews the access token even if it still looks valid, after the API
  /// rejected it with `401`. Throws [SessionExpiredException] or
  /// [AuthException].
  Future<void> forceRefresh();
}

/// Headers accepted by the API in `Development` when Entra is not configured.
class DevHeaderAuthenticator implements Authenticator {
  const DevHeaderAuthenticator({
    required this.userId,
    required this.email,
    required this.name,
  });

  final String userId;
  final String email;
  final String name;

  @override
  Future<bool> isSignedIn() async => true;

  @override
  Future<void> signIn() async {}

  @override
  Future<void> signOut() async {}

  @override
  Future<void> clearSession() async {}

  @override
  Future<void> forceRefresh() async {}

  @override
  Future<Map<String, String>> authHeaders() async => {
    'X-Dev-User-Id': userId,
    'X-Dev-User-Email': email,
    'X-Dev-User-Name': name,
  };
}

/// Sends nothing. Used by release builds when Entra config is absent.
class AnonymousAuthenticator implements Authenticator {
  const AnonymousAuthenticator();

  @override
  Future<bool> isSignedIn() async => false;

  @override
  Future<void> signIn() async {
    throw const AuthException('Authentication is not configured.');
  }

  @override
  Future<void> signOut() async {}

  @override
  Future<void> clearSession() async {}

  @override
  Future<void> forceRefresh() async {}

  @override
  Future<Map<String, String>> authHeaders() async => const {};
}
