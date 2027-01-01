import 'package:flutter/foundation.dart';
import 'package:go_router/go_router.dart';
import 'package:yuzuy/app/web_link_screen.dart';
import 'package:yuzuy/core/auth/auth_state.dart';
import 'package:yuzuy/core/routing/routes.dart';
import 'package:yuzuy/core/routing/web_links.dart';
import 'package:yuzuy/features/alert_channels/presentation/alert_channel_form_screen.dart';
import 'package:yuzuy/features/alert_channels/presentation/alert_channels_screen.dart';
import 'package:yuzuy/features/auth/presentation/sign_in_screen.dart';
import 'package:yuzuy/features/dashboard/presentation/dashboard_screen.dart';
import 'package:yuzuy/features/heartbeats/presentation/heartbeat_detail_screen.dart';
import 'package:yuzuy/features/heartbeats/presentation/heartbeat_form_screen.dart';
import 'package:yuzuy/features/incidents/presentation/incident_detail_screen.dart';
import 'package:yuzuy/features/incidents/presentation/incidents_list_screen.dart';
import 'package:yuzuy/features/monitors/presentation/monitor_detail_screen.dart';
import 'package:yuzuy/features/monitors/presentation/monitor_form_screen.dart';
import 'package:yuzuy/features/settings/presentation/settings_screen.dart';
import 'package:yuzuy/features/teams/presentation/teams_screen.dart';

/// Every screen is nested under the dashboard, so "back" works from deep links.
GoRouter createRouter({
  String initialLocation = Routes.dashboard,
  ValueListenable<AuthStatus>? authListenable,
}) => GoRouter(
  initialLocation: initialLocation,
  refreshListenable: authListenable,
  // Like the web app, unknown paths go home.
  onException: (context, state, router) => router.go(Routes.dashboard),
  redirect: (context, state) {
    final webLink = appLocationForWebLink(state.uri);
    if (webLink != null) return webLink;

    if (authListenable == null) return null;
    final status = authListenable.value;
    final onSignIn = state.matchedLocation == Routes.signIn;
    if (status == AuthStatus.signedOut && !onSignIn) {
      return _returnsAfterSignIn(state.matchedLocation)
          ? Routes.signInThen(
              Uri(
                path: state.uri.path,
                query: state.uri.hasQuery ? state.uri.query : null,
              ).toString(),
            )
          : Routes.signIn;
    }
    if (status == AuthStatus.signedIn && onSignIn) {
      return state.uri.queryParameters['from'] ?? Routes.dashboard;
    }
    return null;
  },
  routes: [
    GoRoute(
      path: Routes.signIn,
      builder: (context, state) => const SignInScreen(),
    ),
    GoRoute(
      path: Routes.dashboard,
      builder: (context, state) => const DashboardScreen(),
      routes: [
        GoRoute(
          path: 'open',
          builder: (context, state) =>
              WebLinkScreen(path: state.uri.queryParameters['path'] ?? ''),
        ),
        GoRoute(
          path: 'teams',
          builder: (context, state) => const TeamsScreen(),
        ),
        GoRoute(
          path: 'settings',
          builder: (context, state) => const SettingsScreen(),
        ),
        // Must come before `:monitorId`.
        GoRoute(
          path: 'teams/:teamId/monitors/new',
          builder: (context, state) =>
              MonitorFormScreen(teamId: state.pathParameters['teamId']!),
        ),
        GoRoute(
          path: 'teams/:teamId/monitors/:monitorId',
          builder: (context, state) => MonitorDetailScreen(
            teamId: state.pathParameters['teamId']!,
            monitorId: state.pathParameters['monitorId']!,
          ),
          routes: [
            GoRoute(
              path: 'edit',
              builder: (context, state) => MonitorFormScreen(
                teamId: state.pathParameters['teamId']!,
                monitorId: state.pathParameters['monitorId'],
              ),
            ),
          ],
        ),
        // Must come before `:monitorId`.
        GoRoute(
          path: 'teams/:teamId/heartbeats/new',
          builder: (context, state) =>
              HeartbeatFormScreen(teamId: state.pathParameters['teamId']!),
        ),
        GoRoute(
          path: 'teams/:teamId/heartbeats/:monitorId',
          builder: (context, state) => HeartbeatDetailScreen(
            teamId: state.pathParameters['teamId']!,
            monitorId: state.pathParameters['monitorId']!,
          ),
          routes: [
            GoRoute(
              path: 'edit',
              builder: (context, state) => HeartbeatFormScreen(
                teamId: state.pathParameters['teamId']!,
                monitorId: state.pathParameters['monitorId'],
              ),
            ),
          ],
        ),
        GoRoute(
          path: 'teams/:teamId/alert-channels',
          builder: (context, state) =>
              AlertChannelsScreen(teamId: state.pathParameters['teamId']!),
          routes: [
            GoRoute(
              path: 'new',
              builder: (context, state) => AlertChannelFormScreen(
                teamId: state.pathParameters['teamId']!,
              ),
            ),
          ],
        ),
        GoRoute(
          path: 'teams/:teamId/incidents',
          builder: (context, state) => IncidentsListScreen(
            teamId: state.pathParameters['teamId']!,
            monitorId: state.uri.queryParameters['monitorId'],
          ),
          routes: [
            GoRoute(
              path: ':incidentId',
              builder: (context, state) => IncidentDetailScreen(
                teamId: state.pathParameters['teamId']!,
                incidentId: state.pathParameters['incidentId']!,
              ),
            ),
          ],
        ),
      ],
    ),
  ],
);

/// Whether signing in should come back here: a link opened while signed out,
/// or a session that expired mid-task. Signing out happens in Settings, and
/// whoever signs in next starts at the dashboard.
bool _returnsAfterSignIn(String location) =>
    location != Routes.dashboard && location != Routes.settings;
