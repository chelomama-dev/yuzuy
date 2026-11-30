import 'package:flutter_test/flutter_test.dart';
import 'package:yuzuy/features/monitors/data/projects_repository.dart';

import '../../../support/contract_examples.dart';
import '../../../support/fake_http_adapter.dart';

void main() {
  test('listProjects parses the contract example', () async {
    final adapter = FakeHttpAdapter(json: projectsJson);
    final repository = HttpProjectsRepository(fakeApiClient(adapter));

    final projects = await repository.listProjects(teamId);

    expect(adapter.last.path, '/api/teams/$teamId/projects');
    expect(projects.single.name, 'Producción');
    expect(projects.single.monitorCount, 4);
  });
}
