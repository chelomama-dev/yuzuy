/// Source of the credentials attached to every API request.
///
/// The Entra External ID implementation will plug in here.
abstract interface class Authenticator {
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
  Future<Map<String, String>> authHeaders() async => {
    'X-Dev-User-Id': userId,
    'X-Dev-User-Email': email,
    'X-Dev-User-Name': name,
  };
}

/// Sends nothing. Used by release builds until real sign-in ships.
class AnonymousAuthenticator implements Authenticator {
  const AnonymousAuthenticator();

  @override
  Future<Map<String, String>> authHeaders() async => const {};
}
