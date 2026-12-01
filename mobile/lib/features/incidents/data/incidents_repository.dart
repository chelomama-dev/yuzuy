import 'package:yuzuy/features/incidents/data/incident_models.dart';

/// Team incidents and acknowledgements. Failures throw `ApiException`.
abstract interface class IncidentsRepository {
  Future<List<IncidentSummary>> listIncidents(
    String teamId, {
    String? monitorId,
    IncidentStatus? status,
    int? limit,
  });

  Future<IncidentDetail> getIncident(String teamId, String incidentId);

  Future<IncidentDetail> acknowledgeIncident(String teamId, String incidentId);
}
