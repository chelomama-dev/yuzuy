import 'package:flutter_test/flutter_test.dart';
import 'package:yuzuy/core/routing/web_links.dart';

void main() {
  const host = 'https://app.getyuzuy.com';
  String? map(String url) => appLocationForWebLink(Uri.parse(url));

  test('moves teamId from the query to the path', () {
    expect(map('$host/incidents/i-1?teamId=t-1'), '/teams/t-1/incidents/i-1');
    expect(map('$host/monitors/m-1?teamId=t-1'), '/teams/t-1/monitors/m-1');
    expect(
      map('$host/monitors/m-1/edit?teamId=t-1'),
      '/teams/t-1/monitors/m-1/edit',
    );
    expect(map('$host/heartbeats/h-1?teamId=t-1'), '/teams/t-1/heartbeats/h-1');
    expect(
      map('$host/heartbeats/h-1/edit?teamId=t-1'),
      '/teams/t-1/heartbeats/h-1/edit',
    );
    expect(map('$host/incidents?teamId=t-1'), '/teams/t-1/incidents');
  });

  test('leaves links without a usable team to the active one', () {
    expect(map('$host/incidents/i-1'), '/open?path=%2Fincidents%2Fi-1');
    expect(
      map('$host/incidents/i-1?teamId=..%2Fme'),
      '/open?path=%2Fincidents%2Fi-1',
    );
  });

  test('sends the monitor list and unknown paths to the dashboard', () {
    expect(map('$host/monitors?teamId=t-1'), '/');
    expect(map('$host/heartbeats?teamId=t-1'), '/');
    expect(map('$host/incidents/..%2Fme?teamId=t-1'), '/');
    expect(map('$host/incidents/a/b/c?teamId=t-1'), '/');
  });

  test('ignores paths the app already has', () {
    expect(map('$host/'), isNull);
    expect(map('$host/teams'), isNull);
    expect(map('$host/settings'), isNull);
    expect(map('/teams/t-1/incidents/i-1'), isNull);
  });
}
