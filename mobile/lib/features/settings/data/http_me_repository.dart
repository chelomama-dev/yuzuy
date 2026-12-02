import 'package:yuzuy/core/api/api_client.dart';
import 'package:yuzuy/features/settings/data/me_repository.dart';
import 'package:yuzuy/features/teams/data/team_models.dart';

class HttpMeRepository implements MeRepository {
  HttpMeRepository(this._api);

  final ApiClient _api;

  @override
  Future<Me> updateMe(MePreferencesPatch patch) async =>
      Me.fromJson(await _api.patchJson('/api/me', body: patch.toJson()));

  @override
  Future<void> deleteMe() => _api.delete('/api/me');
}
