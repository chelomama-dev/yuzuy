/// Paths of the app screens.
abstract final class Routes {
  static const dashboard = '/';
  static const signIn = '/sign-in';
  static const teams = '/teams';
  static const settings = '/settings';

  /// Opens a web app path that doesn't say its team, in the active one.
  static const webLink = '/open';

  /// Sign-in that returns to [location] afterwards.
  static String signInThen(String location) =>
      Uri(path: signIn, queryParameters: {'from': location}).toString();

  static String newMonitor(String teamId) => '/teams/$teamId/monitors/new';

  static String monitor(String teamId, String monitorId) =>
      '/teams/$teamId/monitors/$monitorId';

  static String editMonitor(String teamId, String monitorId) =>
      '${monitor(teamId, monitorId)}/edit';

  static String newHeartbeat(String teamId) => '/teams/$teamId/heartbeats/new';

  static String heartbeat(String teamId, String monitorId) =>
      '/teams/$teamId/heartbeats/$monitorId';

  static String editHeartbeat(String teamId, String monitorId) =>
      '${heartbeat(teamId, monitorId)}/edit';

  static String alertChannels(String teamId) => '/teams/$teamId/alert-channels';

  static String newAlertChannel(String teamId) =>
      '${alertChannels(teamId)}/new';

  static String incidents(String teamId, {String? monitorId}) =>
      monitorId == null
      ? '/teams/$teamId/incidents'
      : '/teams/$teamId/incidents?monitorId=${Uri.encodeQueryComponent(monitorId)}';

  static String incident(String teamId, String incidentId) =>
      '/teams/$teamId/incidents/$incidentId';
}
