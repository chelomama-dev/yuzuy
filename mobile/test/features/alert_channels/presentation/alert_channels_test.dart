import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:yuzuy/core/api/api_exception.dart';
import 'package:yuzuy/core/demo/demo_ids.dart';
import 'package:yuzuy/features/alert_channels/data/alert_channel_models.dart';
import 'package:yuzuy/features/alert_channels/data/fake_alert_channels_repository.dart';

import '../../../support/pump_app.dart';

class _BrokenChannelsRepository extends FakeAlertChannelsRepository {
  @override
  Future<List<AlertChannel>> listChannels(String teamId) async => const [
    AlertChannel(
      channelId: 'c1',
      kind: AlertChannelKind.slack,
      name: '#alerts',
      host: 'hooks.slack.com',
      lastSentAt: null,
      lastError: 'HTTP 404',
      isDisabled: true,
    ),
  ];

  @override
  Future<AlertChannelTest> testChannel(String teamId, String channelId) async =>
      const AlertChannelTest(delivered: false, error: 'timeout');

  @override
  Future<CreatedAlertChannel> createChannel(
    String teamId,
    AlertChannelDraft draft,
  ) async => throw const ApiException(
    statusCode: 400,
    errors: {
      'url': ['Must be a Discord webhook URL.'],
    },
  );
}

void main() {
  const channels = '/teams/${DemoIds.coreTeam}/alert-channels';

  testWidgets('adds a webhook, shows its secret once, tests and deletes it', (
    tester,
  ) async {
    await pumpApp(tester, location: '/teams');
    await tapVisible(tester, find.byKey(const Key('alert-channels-tile')));
    expect(find.text('#ops'), findsOneWidget);

    await tester.tap(find.text('Añadir canal'));
    await tester.pumpAndSettle();
    await tester.tap(find.byKey(const Key('field-kind')));
    await tester.pumpAndSettle();
    await tester.tap(find.text('Webhook').last);
    await tester.pumpAndSettle();
    await tester.enterText(find.byKey(const Key('field-name')), 'Servidor');
    await tester.enterText(
      find.byKey(const Key('field-url')),
      'https://example.com/hook?key=secreta',
    );
    await tapVisible(tester, find.text('Añadir canal'));

    expect(find.text('whsec_demo1'), findsOneWidget);
    // Back must not lose it.
    await tester.binding.handlePopRoute();
    await tester.pumpAndSettle();
    expect(find.text('whsec_demo1'), findsOneWidget);
    await tester.tap(find.text('Ya lo he guardado'));
    await tester.pumpAndSettle();

    final card = find.byKey(const Key('channel-Servidor'));
    expect(card, findsOneWidget);
    expect(find.text('Webhook · example.com'), findsOneWidget);
    expect(find.textContaining('secreta'), findsNothing);

    await tapVisible(
      tester,
      find.descendant(of: card, matching: find.text('Enviar prueba')),
    );
    expect(find.text('Prueba enviada a «Servidor».'), findsOneWidget);
    await tester.pumpAndSettle(const Duration(seconds: 5));

    await tapVisible(
      tester,
      find.descendant(of: card, matching: find.text('Eliminar')),
    );
    expect(find.text('¿Eliminar «Servidor»?'), findsOneWidget);
    await tester.tap(find.text('Eliminar').last);
    await tester.pumpAndSettle();
    expect(card, findsNothing);
  });

  testWidgets('members can look but not change anything', (tester) async {
    await pumpApp(tester, location: '/teams/${DemoIds.webTeam}/alert-channels');

    expect(find.textContaining('Solo los administradores'), findsOneWidget);
    expect(find.text('Este equipo aún no tiene canales.'), findsOneWidget);
    expect(find.text('Añadir canal'), findsNothing);
  });

  testWidgets('explains a channel that is off and a test that fails', (
    tester,
  ) async {
    await pumpApp(
      tester,
      location: channels,
      alertChannels: _BrokenChannelsRepository(),
    );
    expect(
      find.textContaining('Desactivado: su URL ya no funciona (HTTP 404)'),
      findsOneWidget,
    );

    await tester.tap(find.text('Enviar prueba'));
    await tester.pumpAndSettle();
    expect(
      find.text('La prueba no llegó a «#alerts»: no respondió a tiempo'),
      findsOneWidget,
    );
  });

  testWidgets('explains a wrong URL for its kind', (tester) async {
    await pumpApp(
      tester,
      location: '$channels/new',
      alertChannels: _BrokenChannelsRepository(),
    );
    await tester.enterText(find.byKey(const Key('field-name')), '#ops');
    await tester.enterText(find.byKey(const Key('field-url')), 'discord.com');
    await tapVisible(tester, find.text('Añadir canal'));
    expect(find.textContaining('Esa no es una URL'), findsOneWidget);

    // Right shape, but the API rejects it.
    await tester.enterText(
      find.byKey(const Key('field-url')),
      'https://example.com/hook',
    );
    await tapVisible(tester, find.text('Añadir canal'));
    expect(find.textContaining('Esa no es una URL'), findsOneWidget);
    expect(find.byKey(const Key('field-url')), findsOneWidget);
  });

  testWidgets('supports large system text without overflowing', (tester) async {
    tester.platformDispatcher.textScaleFactorTestValue = 2;
    addTearDown(tester.platformDispatcher.clearTextScaleFactorTestValue);

    await pumpApp(tester, location: channels);
    expect(tester.takeException(), isNull);
    await pumpApp(tester, location: '$channels/new');
    expect(tester.takeException(), isNull);
  });
}
