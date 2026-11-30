import 'package:flutter_test/flutter_test.dart';
import 'package:yuzuy/core/models/monitor_status.dart';
import 'package:yuzuy/features/dashboard/data/team_health.dart';
import 'package:yuzuy/features/monitors/data/monitor_models.dart';

import '../../../support/contract_examples.dart';

MonitorSummary monitor(String name, String status) => MonitorSummary.fromJson({
  ...monitorSummaryJson,
  'monitorId': name,
  'name': name,
  'status': status,
});

void main() {
  test('counts by status and reports the worst one', () {
    final health = TeamHealth.of([
      monitor('a', 'up'),
      monitor('b', 'degraded'),
      monitor('c', 'down'),
      monitor('d', 'up'),
      monitor('e', 'paused'),
    ]);

    expect(health.count(MonitorStatus.up), 2);
    expect(health.count(MonitorStatus.down), 1);
    expect(health.total, 5);
    expect(health.overall, MonitorStatus.down);
  });

  test('degraded beats up, and paused only when nothing runs', () {
    expect(
      TeamHealth.of([monitor('a', 'up'), monitor('b', 'degraded')]).overall,
      MonitorStatus.degraded,
    );
    expect(
      TeamHealth.of([monitor('a', 'up'), monitor('b', 'paused')]).overall,
      MonitorStatus.up,
    );
    expect(
      TeamHealth.of([monitor('a', 'paused')]).overall,
      MonitorStatus.paused,
    );
  });

  test('does not claim a team is paused when statuses are unknown', () {
    expect(
      TeamHealth.of([monitor('a', 'flapping')]).overall,
      MonitorStatus.unknown,
    );
    expect(TeamHealth.of(const []).overall, MonitorStatus.paused);
  });

  test('sorts the monitors that need attention first, then by name', () {
    final sorted = sortByUrgency([
      monitor('z-up', 'up'),
      monitor('paused', 'paused'),
      monitor('down', 'down'),
      monitor('A-up', 'up'),
      monitor('slow', 'degraded'),
    ]);

    expect(sorted.map((m) => m.name), [
      'down',
      'slow',
      'A-up',
      'z-up',
      'paused',
    ]);
  });
}
