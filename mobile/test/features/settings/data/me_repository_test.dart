import 'package:flutter_test/flutter_test.dart';
import 'package:yuzuy/core/api/api_exception.dart';
import 'package:yuzuy/features/settings/data/demo_me_repository.dart';
import 'package:yuzuy/features/settings/data/http_me_repository.dart';
import 'package:yuzuy/features/settings/data/me_repository.dart';
import 'package:yuzuy/features/teams/data/fake_teams_repository.dart';
import 'package:yuzuy/features/teams/data/team_models.dart';

import '../../../support/contract_examples.dart' as contract;
import '../../../support/fake_http_adapter.dart';

void main() {
  group('HttpMeRepository', () {
    test('sends PATCH /api/me and parses the updated profile', () async {
      final adapter = FakeHttpAdapter(
        json: {
          ...contract.meJson,
          'timeZone': 'Atlantic/Canary',
          'quietHoursStart': '22:30',
          'quietHoursEnd': '06:30',
        },
      );
      final repository = HttpMeRepository(fakeApiClient(adapter));

      final updated = await repository.updateMe(
        const MePreferencesPatch(
          timeZone: 'Atlantic/Canary',
          quietHoursStart: '22:30',
          quietHoursEnd: '06:30',
        ),
      );

      expect(adapter.last.method, 'PATCH');
      expect(adapter.last.path, '/api/me');
      expect(adapter.lastBody, {
        'timeZone': 'Atlantic/Canary',
        'quietHoursStart': '22:30',
        'quietHoursEnd': '06:30',
      });
      expect(updated.timeZone, 'Atlantic/Canary');
      expect(updated.quietHoursStart, '22:30');
      expect(updated.quietHoursEnd, '06:30');
    });

    test('sends only the given fields for a partial patch', () async {
      final adapter = FakeHttpAdapter(
        json: {...contract.meJson, 'language': 'en'},
      );
      final repository = HttpMeRepository(fakeApiClient(adapter));

      final updated = await repository.updateMe(
        const MePreferencesPatch.only(language: 'en'),
      );

      expect(adapter.lastBody, {'language': 'en'});
      expect(updated.language, 'en');
      expect(updated.timeZoneChosen, isTrue);
    });

    test('reads a profile still on the default time zone', () {
      final me = Me.fromJson({
        ...contract.meJson,
        'language': null,
        'timeZone': 'UTC',
        'timeZoneChosen': false,
      });

      expect(me.language, isNull);
      expect(me.timeZone, 'UTC');
      expect(me.timeZoneChosen, isFalse);
    });

    test('sends explicit nulls to disable quiet hours', () async {
      final adapter = FakeHttpAdapter(
        json: {
          ...contract.meJson,
          'quietHoursStart': null,
          'quietHoursEnd': null,
        },
      );
      final repository = HttpMeRepository(fakeApiClient(adapter));

      final updated = await repository.updateMe(
        const MePreferencesPatch(
          timeZone: 'UTC',
          quietHoursStart: null,
          quietHoursEnd: null,
        ),
      );

      expect(adapter.lastBody, {
        'timeZone': 'UTC',
        'quietHoursStart': null,
        'quietHoursEnd': null,
      });
      expect(updated.quietHoursStart, isNull);
      expect(updated.quietHoursEnd, isNull);
    });
  });

  group('DemoMeRepository', () {
    test(
      'updates FakeTeamsRepository preferences and validates format',
      () async {
        final teams = FakeTeamsRepository();
        final repository = DemoMeRepository(teamsRepository: teams);

        final updated = await repository.updateMe(
          const MePreferencesPatch(
            timeZone: 'America/Mexico_City',
            quietHoursStart: '22:00',
            quietHoursEnd: '06:00',
          ),
        );
        expect(updated.timeZone, 'America/Mexico_City');
        expect(updated.quietHoursStart, '22:00');
        expect(updated.quietHoursEnd, '06:00');
        expect((await teams.getMe()).timeZone, 'America/Mexico_City');

        final cleared = await repository.updateMe(
          const MePreferencesPatch(
            timeZone: 'UTC',
            quietHoursStart: null,
            quietHoursEnd: null,
          ),
        );
        expect(cleared.quietHoursStart, isNull);
        expect(cleared.quietHoursEnd, isNull);

        expect(
          () => repository.updateMe(
            const MePreferencesPatch(
              timeZone: 'UTC',
              quietHoursStart: '23:00',
              quietHoursEnd: null,
            ),
          ),
          throwsA(
            isA<ApiException>().having((e) => e.statusCode, 'status', 400),
          ),
        );
      },
    );
  });
}
