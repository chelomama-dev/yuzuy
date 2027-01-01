import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:yuzuy/core/providers.dart';
import 'package:yuzuy/features/alert_channels/data/alert_channel_models.dart';
import 'package:yuzuy/features/alert_channels/data/alert_channels_repository.dart';
import 'package:yuzuy/features/alert_channels/data/fake_alert_channels_repository.dart';

final alertChannelsRepositoryProvider = Provider<AlertChannelsRepository>(
  (ref) => ref.watch(appConfigProvider).demoMode
      ? FakeAlertChannelsRepository(latency: demoLatency)
      : HttpAlertChannelsRepository(ref.watch(apiClientProvider)),
);

final alertChannelsProvider = FutureProvider.autoDispose
    .family<List<AlertChannel>, String>(
      (ref, teamId) =>
          ref.watch(alertChannelsRepositoryProvider).listChannels(teamId),
    );

final alertChannelActionsProvider = Provider<AlertChannelActions>(
  AlertChannelActions.new,
);

/// Writes, followed by the refresh of the list.
class AlertChannelActions {
  AlertChannelActions(this._ref);

  final Ref _ref;

  AlertChannelsRepository get _repository =>
      _ref.read(alertChannelsRepositoryProvider);

  Future<CreatedAlertChannel> create(
    String teamId,
    AlertChannelDraft draft,
  ) async {
    final created = await _repository.createChannel(teamId, draft);
    _ref.invalidate(alertChannelsProvider(teamId));
    return created;
  }

  Future<AlertChannelTest> test(String teamId, String channelId) async {
    final result = await _repository.testChannel(teamId, channelId);
    // The API also records the failures.
    _ref.invalidate(alertChannelsProvider(teamId));
    return result;
  }

  Future<void> delete(String teamId, String channelId) async {
    await _repository.deleteChannel(teamId, channelId);
    _ref.invalidate(alertChannelsProvider(teamId));
  }
}
