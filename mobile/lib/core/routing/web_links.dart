import 'package:yuzuy/core/routing/routes.dart';

final _id = RegExp(r'^[A-Za-z0-9-]+$');

/// App location for a web app URL (`https://app.getyuzuy.com/...`), or `null`
/// when [uri] is already an app location (`/`, `/teams`, `/settings`...).
///
/// The web app keeps the team in `?teamId=` (`/incidents/{id}?teamId=...`, as
/// in alert emails); here it is part of the path.
String? appLocationForWebLink(Uri uri) {
  final segments = uri.pathSegments.where((s) => s.isNotEmpty).toList();
  final isWebLink = switch (segments) {
    ['monitors' || 'heartbeats' || 'incidents', ...] => true,
    _ => false,
  };
  if (!isWebLink) return null;

  final isKnown = switch (segments) {
    ['incidents'] => true,
    ['monitors' || 'heartbeats' || 'incidents', final id] => _id.hasMatch(id),
    ['monitors' || 'heartbeats', final id, 'edit'] => _id.hasMatch(id),
    _ => false, // The dashboard lists monitors and heartbeats.
  };
  if (!isKnown) return Routes.dashboard;

  final path = '/${segments.join('/')}';
  final teamId = uri.queryParameters['teamId'];
  if (teamId == null || !_id.hasMatch(teamId)) {
    return Uri(
      path: Routes.webLink,
      queryParameters: {'path': path},
    ).toString();
  }
  return '/teams/$teamId$path';
}
