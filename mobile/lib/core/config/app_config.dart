class AppConfig {
  const AppConfig({
    required this.apiBaseUrl,
    required this.demoMode,
    this.devUserId = 'dev-user',
    this.devUserEmail = 'dev@getyuzuy.com',
    this.devUserName = 'Dev',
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
    );
  }

  final String apiBaseUrl;
  final bool demoMode;

  /// Identity sent to a `Development` API without Entra (see `docs/api.md`).
  final String devUserId;
  final String devUserEmail;
  final String devUserName;
}
