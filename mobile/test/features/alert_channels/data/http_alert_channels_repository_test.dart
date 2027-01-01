import 'package:flutter_test/flutter_test.dart';
import 'package:yuzuy/core/preferences/language_provider.dart';
import 'package:yuzuy/features/alert_channels/data/alert_channel_models.dart';
import 'package:yuzuy/features/alert_channels/data/alert_channels_repository.dart';

import '../../../support/contract_examples.dart';
import '../../../support/fake_http_adapter.dart';

void main() {
  late FakeHttpAdapter adapter;
  late HttpAlertChannelsRepository repository;
  const base = '/api/teams/$teamId/alert-channels';

  setUp(() {
    adapter = FakeHttpAdapter();
    repository = HttpAlertChannelsRepository(fakeApiClient(adapter));
  });

  test('lists channels, also of kinds this version does not know', () async {
    adapter.json = {
      'channels': [
        alertChannelJson,
        {
          ...alertChannelJson,
          'kind': 'telegram',
          'lastSentAt': null,
          'lastError': 'HTTP 404',
          'isDisabled': true,
        },
      ],
    };

    final channels = await repository.listChannels(teamId);

    expect(adapter.last.path, base);
    expect(channels.first.kind, AlertChannelKind.discord);
    expect(channels.first.lastSentAt, DateTime.utc(2026, 12, 31, 14));
    expect(channels.last.kind, AlertChannelKind.unknown);
    expect(channels.last.isDisabled, isTrue);
  });

  test('creates a channel and reads its signing secret', () async {
    adapter.json = {
      'channel': {...alertChannelJson, 'kind': 'webhook'},
      'signingSecret': 'whsec_example',
    };

    final created = await repository.createChannel(
      teamId,
      const AlertChannelDraft(
        kind: AlertChannelKind.webhook,
        name: 'Server',
        url: 'https://example.com/hook',
        language: AppLanguage.es,
      ),
    );

    expect(adapter.last.method, 'POST');
    expect(adapter.last.path, base);
    expect(adapter.lastBody, {
      'kind': 'webhook',
      'name': 'Server',
      'url': 'https://example.com/hook',
      'language': 'es',
    });
    expect(created.signingSecret, 'whsec_example');
  });

  test('tests and deletes a channel', () async {
    adapter.json = {'delivered': false, 'error': 'timeout'};
    final result = await repository.testChannel(teamId, 'c1');
    expect(adapter.last.method, 'POST');
    expect(adapter.last.path, '$base/c1/test');
    expect(result.delivered, isFalse);
    expect(result.error, 'timeout');

    adapter
      ..json = null
      ..status = 204;
    await repository.deleteChannel(teamId, 'c1');
    expect(adapter.last.method, 'DELETE');
    expect(adapter.last.path, '$base/c1');
  });
}
