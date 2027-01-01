import 'package:yuzuy/core/api/api_exception.dart';
import 'package:yuzuy/core/demo/demo_ids.dart';
import 'package:yuzuy/features/alert_channels/data/alert_channel_models.dart';
import 'package:yuzuy/features/alert_channels/data/alert_channels_repository.dart';

/// In-memory data for `--dart-define=DEMO=true`, shaped like the API responses.
class FakeAlertChannelsRepository implements AlertChannelsRepository {
  FakeAlertChannelsRepository({
    DateTime Function()? clock,
    this.latency = Duration.zero,
  }) : _clock = clock ?? DateTime.now {
    _channels[DemoIds.coreTeam] = [
      AlertChannel(
        channelId: 'demo-channel-1',
        kind: AlertChannelKind.discord,
        name: '#ops',
        host: 'discord.com',
        lastSentAt: _clock().toUtc().subtract(const Duration(hours: 3)),
        lastError: null,
        isDisabled: false,
      ),
    ];
  }

  final DateTime Function() _clock;
  final Duration latency;
  final _channels = <String, List<AlertChannel>>{};
  var _created = 0;

  Future<void> _delay() async {
    if (latency > Duration.zero) await Future<void>.delayed(latency);
  }

  @override
  Future<List<AlertChannel>> listChannels(String teamId) async {
    await _delay();
    return List.of(_channels[teamId] ?? const []);
  }

  @override
  Future<CreatedAlertChannel> createChannel(
    String teamId,
    AlertChannelDraft draft,
  ) async {
    await _delay();
    final id = ++_created;
    final channel = AlertChannel(
      channelId: 'demo-channel-new-$id',
      kind: draft.kind,
      name: draft.name,
      host: Uri.parse(draft.url).host,
      lastSentAt: null,
      lastError: null,
      isDisabled: false,
    );
    (_channels[teamId] ??= []).add(channel);
    return CreatedAlertChannel(
      channel: channel,
      signingSecret: draft.kind == AlertChannelKind.webhook
          ? 'whsec_demo$id'
          : null,
    );
  }

  @override
  Future<AlertChannelTest> testChannel(String teamId, String channelId) async {
    await _delay();
    final channels = _channels[teamId] ?? [];
    final index = channels.indexWhere((c) => c.channelId == channelId);
    if (index < 0) throw const ApiException(statusCode: 404);
    final channel = channels[index];
    channels[index] = AlertChannel(
      channelId: channel.channelId,
      kind: channel.kind,
      name: channel.name,
      host: channel.host,
      lastSentAt: _clock().toUtc(),
      lastError: null,
      isDisabled: false,
    );
    return const AlertChannelTest(delivered: true, error: null);
  }

  @override
  Future<void> deleteChannel(String teamId, String channelId) async {
    await _delay();
    _channels[teamId]?.removeWhere((c) => c.channelId == channelId);
  }
}
