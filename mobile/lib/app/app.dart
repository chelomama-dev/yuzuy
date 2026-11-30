import 'package:flutter/material.dart';
import 'package:flutter_localizations/flutter_localizations.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_riverpod/misc.dart';
import 'package:yuzuy/app/router.dart';
import 'package:yuzuy/app/theme.dart';
import 'package:yuzuy/core/config/app_config.dart';
import 'package:yuzuy/core/providers.dart';
import 'package:yuzuy/core/routing/routes.dart';

/// Dependency scope of the app.
class YuzuyScope extends StatelessWidget {
  const YuzuyScope({
    required this.config,
    required this.child,
    this.overrides = const [],
    super.key,
  });

  final AppConfig config;
  final List<Override> overrides;
  final Widget child;

  @override
  Widget build(BuildContext context) => ProviderScope(
    // Failures are shown with a "Reintentar" button instead of retrying alone.
    retry: (retryCount, error) => null,
    overrides: [appConfigProvider.overrideWithValue(config), ...overrides],
    child: child,
  );
}

class YuzuyApp extends StatefulWidget {
  const YuzuyApp({this.initialLocation = Routes.dashboard, super.key});

  final String initialLocation;

  @override
  State<YuzuyApp> createState() => _YuzuyAppState();
}

class _YuzuyAppState extends State<YuzuyApp> {
  late final _router = createRouter(initialLocation: widget.initialLocation);

  @override
  void dispose() {
    _router.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) => MaterialApp.router(
    title: 'Yuzuy',
    debugShowCheckedModeBanner: false,
    themeMode: ThemeMode.system,
    theme: AppTheme.light(),
    darkTheme: AppTheme.dark(),
    locale: const Locale('es', 'ES'),
    supportedLocales: const [Locale('es', 'ES')],
    localizationsDelegates: GlobalMaterialLocalizations.delegates,
    routerConfig: _router,
  );
}
