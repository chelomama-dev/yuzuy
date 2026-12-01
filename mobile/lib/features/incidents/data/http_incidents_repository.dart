import 'package:yuzuy/core/api/api_client.dart';
import 'package:yuzuy/features/incidents/data/incident_models.dart';
import 'package:yuzuy/features/incidents/data/incidents_repository.dart';

class HttpIncidentsRepository implements IncidentsRepository {
  HttpIncidentsRepository(this._api);

  final ApiClient _api;

  @override
  Future<List<IncidentSummary>> listIncidents(
    String teamId, {
    String? monitorId,
    IncidentStatus? status,
    int? limit,
  }) async {
    final json = await _api.getJson(
      '/api/teams/$teamId/incidents',
      query: {
        'monitorId': ?monitorId,
        'status': ?status?.name,
        'limit': ?limit,
      },
    );
    return [
      for (final item in json['incidents'] as List<dynamic>)
        IncidentSummary.fromJson(item as Map<String, dynamic>),
    ];
  }

  @override
  Future<IncidentDetail> getIncident(String teamId, String incidentId) async =>
      IncidentDetail.fromJson(
        await _api.getJson('/api/teams/$teamId/incidents/$incidentId'),
      );

  @override
  Future<IncidentDetail> acknowledgeIncident(
    String teamId,
    String incidentId,
  ) async => IncidentDetail.fromJson(
    await _api.postJson('/api/teams/$teamId/incidents/$incidentId/acknowledge'),
  );
}
