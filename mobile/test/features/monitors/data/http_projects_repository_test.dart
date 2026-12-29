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
    expect(projects.single.heartbeatCount, 1);
  });

  test('createProject posts the name and parses the project', () async {
    final adapter = FakeHttpAdapter(
      status: 201,
      json: (projectsJson['projects'] as List<dynamic>).single,
    );
    final repository = HttpProjectsRepository(fakeApiClient(adapter));

    final project = await repository.createProject(teamId, 'Producción');

    expect(adapter.last.method, 'POST');
    expect(adapter.last.path, '/api/teams/$teamId/projects');
    expect(adapter.lastBody, {'name': 'Producción'});
    expect(project.name, 'Producción');
  });

  test('deleteProject sends a DELETE', () async {
    final adapter = FakeHttpAdapter(status: 204);
    final repository = HttpProjectsRepository(fakeApiClient(adapter));

    await repository.deleteProject(teamId, 'p-1');

    expect(adapter.last.method, 'DELETE');
    expect(adapter.last.path, '/api/teams/$teamId/projects/p-1');
  });
}
