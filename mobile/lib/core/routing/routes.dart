/// Paths of the app screens.
abstract final class Routes {
  static const dashboard = '/';
  static const teams = '/teams';

  static String newMonitor(String teamId) => '/teams/$teamId/monitors/new';

  static String monitor(String teamId, String monitorId) =>
      '/teams/$teamId/monitors/$monitorId';

  static String editMonitor(String teamId, String monitorId) =>
      '${monitor(teamId, monitorId)}/edit';
}
