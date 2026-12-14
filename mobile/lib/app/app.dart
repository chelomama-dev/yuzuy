import 'package:cupertino_ui/cupertino_ui.dart';
import 'package:flutter_localizations/flutter_localizations.dart'
    show GlobalWidgetsLocalizations;
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_riverpod/misc.dart';
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';
import 'package:yuzuy/app/router.dart';
import 'package:yuzuy/app/theme.dart';
import 'package:yuzuy/core/auth/auth_state.dart';
import 'package:yuzuy/core/config/app_config.dart';
import 'package:yuzuy/core/preferences/language_provider.dart';
import 'package:yuzuy/core/preferences/theme_mode_provider.dart';
import 'package:yuzuy/core/providers.dart';
import 'package:yuzuy/core/routing/routes.dart';
import 'package:yuzuy/l10n/l10n.dart';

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
    // Failures are shown with a "Retry" button instead of retrying alone.
    retry: (retryCount, error) => null,
    overrides: [appConfigProvider.overrideWithValue(config), ...overrides],
    child: child,
  );
}

class YuzuyApp extends ConsumerStatefulWidget {
  const YuzuyApp({this.initialLocation = Routes.dashboard, super.key});

  final String initialLocation;

  @override
  ConsumerState<YuzuyApp> createState() => _YuzuyAppState();
}

class _YuzuyAppState extends ConsumerState<YuzuyApp> {
  late final ValueNotifier<AuthStatus> _authNotifier;
  late final GoRouter _router;

  @override
  void initState() {
    super.initState();
    final config = ref.read(appConfigProvider);
    final initialStatus = config.demoMode || !config.hasEntraConfig
        ? AuthStatus.signedIn
        : AuthStatus.checking;
    _authNotifier = ValueNotifier<AuthStatus>(initialStatus);
    _router = createRouter(
      initialLocation: widget.initialLocation,
      authListenable: _authNotifier,
    );
  }

  @override
  void dispose() {
    _router.dispose();
    _authNotifier.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final config = ref.watch(appConfigProvider);
    if (!config.demoMode && config.hasEntraConfig) {
      ref.listen<AsyncValue<AuthStatus>>(authStateProvider, (_, next) {
        final status = next.value;
        if (status != null && _authNotifier.value != status) {
          _authNotifier.value = status;
        }
      });
    }

    return MaterialApp.router(
      onGenerateTitle: (context) => context.l10n.appTitle,
      debugShowCheckedModeBanner: false,
      themeMode: ref.watch(themeModeProvider),
      theme: AppTheme.light(),
      darkTheme: AppTheme.dark(),
      locale: ref.watch(languageProvider).locale,
      supportedLocales: AppLocalizations.supportedLocales,
      localizationsDelegates: const [
        AppLocalizations.delegate,
        GlobalMaterialLocalizations.delegate,
        GlobalWidgetsLocalizations.delegate,
        GlobalCupertinoLocalizations.delegate,
      ],
      routerConfig: _router,
    );
  }
}
