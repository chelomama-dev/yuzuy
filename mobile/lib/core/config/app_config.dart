class AppConfig {
  /// User-facing release version shown in the app UI. It must equal the
  /// `version:` in `pubspec.yaml` (without the `+build` part), which is the
  /// version of the AAB uploaded to Google Play; a test enforces it.
  static const appVersion = '0.1.3';

  const AppConfig({
    required this.apiBaseUrl,
    required this.demoMode,
    this.devUserId = 'dev-user',
    this.devUserEmail = 'dev@getyuzuy.com',
    this.devUserName = 'Dev',
    this.entraTenantSubdomain = '',
    this.entraTenantId = '',
    this.entraClientId = '',
    this.entraApiScope = '',
    this.entraRedirectUri = 'dev.chelomama.yuzuy://auth',
  });

  factory AppConfig.fromEnvironment() {
    return const AppConfig(
      apiBaseUrl: String.fromEnvironment(
        'API_BASE_URL',
        defaultValue: 'http://10.0.2.2:5080',
      ),
      demoMode: bool.fromEnvironment('DEMO', defaultValue: false),
      devUserId: String.fromEnvironment(
        'DEV_USER_ID',
        defaultValue: 'dev-user',
      ),
      devUserEmail: String.fromEnvironment(
        'DEV_USER_EMAIL',
        defaultValue: 'dev@getyuzuy.com',
      ),
      devUserName: String.fromEnvironment('DEV_USER_NAME', defaultValue: 'Dev'),
      entraTenantSubdomain: String.fromEnvironment('ENTRA_TENANT_SUBDOMAIN'),
      entraTenantId: String.fromEnvironment('ENTRA_TENANT_ID'),
      entraClientId: String.fromEnvironment('ENTRA_CLIENT_ID'),
      entraApiScope: String.fromEnvironment('ENTRA_API_SCOPE'),
      entraRedirectUri: String.fromEnvironment(
        'ENTRA_REDIRECT_URI',
        defaultValue: 'dev.chelomama.yuzuy://auth',
      ),
    );
  }

  final String apiBaseUrl;
  final bool demoMode;

  /// Identity sent to a `Development` API without Entra (see `docs/api.md`).
  final String devUserId;
  final String devUserEmail;
  final String devUserName;

  /// Microsoft Entra External ID (CIAM) configuration from `config/azure.json`.
  final String entraTenantSubdomain;
  final String entraTenantId;
  final String entraClientId;
  final String entraApiScope;
  final String entraRedirectUri;

  bool get hasEntraConfig =>
      entraTenantId.trim().isNotEmpty &&
      entraClientId.trim().isNotEmpty &&
      entraApiScope.trim().isNotEmpty;

  String get entraDiscoveryUrl {
    final host = entraTenantSubdomain.trim().isNotEmpty
        ? entraTenantSubdomain.trim()
        : entraTenantId.trim();
    return 'https://$host.ciamlogin.com/${entraTenantId.trim()}/v2.0/.well-known/openid-configuration';
  }
}
