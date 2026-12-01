/// Paths of the app screens.
abstract final class Routes {
  static const dashboard = '/';
  static const signIn = '/sign-in';
  static const teams = '/teams';
  static const settings = '/settings';

  static String newMonitor(String teamId) => '/teams/$teamId/monitors/new';

  static String monitor(String teamId, String monitorId) =>
      '/teams/$teamId/monitors/$monitorId';

  static String editMonitor(String teamId, String monitorId) =>
      '${monitor(teamId, monitorId)}/edit';

  static String incidents(String teamId, {String? monitorId}) =>
      monitorId == null
      ? '/teams/$teamId/incidents'
      : '/teams/$teamId/incidents?monitorId=${Uri.encodeQueryComponent(monitorId)}';

  static String incident(String teamId, String incidentId) =>
      '/teams/$teamId/incidents/$incidentId';
}
