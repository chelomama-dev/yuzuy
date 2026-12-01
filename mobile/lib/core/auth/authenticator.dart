/// Thrown when the user dismisses the interactive sign-in browser tab.
class AuthCancelledException implements Exception {
  const AuthCancelledException();
}

/// Thrown when interactive sign-in or token refresh fails.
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
  Future<Map<String, String>> authHeaders();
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
    throw const AuthException('Falta la configuración de autenticación.');
  }

  @override
  Future<void> signOut() async {}

  @override
  Future<Map<String, String>> authHeaders() async => const {};
}
