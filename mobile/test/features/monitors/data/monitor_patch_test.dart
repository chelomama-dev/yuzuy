import 'package:flutter_test/flutter_test.dart';
import 'package:yuzuy/features/monitors/data/monitor_models.dart';

import '../../../support/contract_examples.dart';

void main() {
  final original = MonitorDetail.fromJson(monitorDetailJson);

  MonitorDraft draft({
    String? name,
    String? projectIdValue = projectId,
    Map<String, String>? headers,
    String? body,
    List<Assertion>? assertions,
  }) => MonitorDraft(
    projectId: projectIdValue,
    name: name ?? original.name,
    url: original.url,
    httpMethod: original.httpMethod,
    headers: headers,
    body: body,
    intervalSeconds: original.intervalSeconds,
    timeoutMs: original.timeoutMs,
    assertions: assertions ?? original.assertions,
  );

  test('is empty when nothing changed', () {
    final patch = MonitorPatch.diff(original, draft());

    expect(patch.toJson(), isEmpty);
    expect(patch.isEmpty, isTrue);
  });

  test('contains only the changed fields', () {
    final patch = MonitorPatch.diff(original, draft(name: 'Pagos'));

    expect(patch.toJson(), {'name': 'Pagos'});
  });

  test('sends an explicit null to clear the project', () {
    final patch = MonitorPatch.diff(original, draft(projectIdValue: null));

    expect(patch.toJson(), {'projectId': null});
  });

  test('never touches stored secrets unless asked to replace them', () {
    final patch = MonitorPatch.diff(
      original,
      draft(headers: {'X-A': '1'}, body: 'x'),
    );

    expect(patch.toJson(), isEmpty);
  });

  test('replaces headers and body when asked, {} and null clear them', () {
    final patch = MonitorPatch.diff(
      original,
      draft(),
      replaceHeaders: true,
      replaceBody: true,
    );

    expect(patch.toJson(), {'headers': <String, String>{}, 'body': null});
  });

  test('sends the full assertion list when any assertion changes', () {
    final patch = MonitorPatch.diff(original, draft(assertions: const []));

    expect(patch.toJson(), {'assertions': <Object>[]});
  });
}
