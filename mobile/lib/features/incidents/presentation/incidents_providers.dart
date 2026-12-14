import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:yuzuy/core/providers.dart';
import 'package:yuzuy/features/incidents/data/demo_incidents_repository.dart';
import 'package:yuzuy/features/incidents/data/http_incidents_repository.dart';
import 'package:yuzuy/features/incidents/data/incident_models.dart';
import 'package:yuzuy/features/incidents/data/incidents_repository.dart';
import 'package:yuzuy/core/preferences/language_provider.dart';

typedef IncidentsQuery = ({
  String teamId,
  String? monitorId,
  IncidentStatus? status,
});

typedef IncidentKey = ({String teamId, String incidentId});

final incidentsRepositoryProvider = Provider<IncidentsRepository>(
  (ref) => ref.watch(appConfigProvider).demoMode
      ? DemoIncidentsRepository(
          clock: ref.watch(clockProvider),
          latency: demoLatency,
          texts: () => ref.read(appLocalizationsProvider),
        )
      : HttpIncidentsRepository(ref.watch(apiClientProvider)),
);

final incidentsProvider = FutureProvider.autoDispose
    .family<List<IncidentSummary>, IncidentsQuery>(
      (ref, query) => ref
          .watch(incidentsRepositoryProvider)
          .listIncidents(
            query.teamId,
            monitorId: query.monitorId,
            status: query.status,
          ),
    );

final incidentDetailProvider = FutureProvider.autoDispose
    .family<IncidentDetail, IncidentKey>(
      (ref, key) => ref
          .watch(incidentsRepositoryProvider)
          .getIncident(key.teamId, key.incidentId),
    );

final incidentActionsProvider = Provider<IncidentActions>(IncidentActions.new);

class IncidentActions {
  IncidentActions(this._ref);

  final Ref _ref;

  IncidentsRepository get _repository => _ref.read(incidentsRepositoryProvider);

  Future<IncidentDetail> acknowledge(IncidentKey key) async {
    final updated = await _repository.acknowledgeIncident(
      key.teamId,
      key.incidentId,
    );
    _ref
      ..invalidate(incidentDetailProvider(key))
      ..invalidate(incidentsProvider);
    return updated;
  }
}
