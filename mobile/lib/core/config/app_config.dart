class AppConfig {
  const AppConfig({
    required this.apiBaseUrl,
    required this.demoMode,
  });

  factory AppConfig.fromEnvironment() {
    return const AppConfig(
      apiBaseUrl: String.fromEnvironment(
        'API_BASE_URL',
        defaultValue: 'http://10.0.2.2:5080',
      ),
      demoMode: bool.fromEnvironment('DEMO', defaultValue: false),
    );
  }

  final String apiBaseUrl;
  final bool demoMode;
}
