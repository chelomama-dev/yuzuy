import 'package:flutter_test/flutter_test.dart';
import 'package:yuzuy/features/incidents/data/response_diff.dart';

void main() {
  group('formatSnapshotBody', () {
    test('pretty-prints valid JSON objects and arrays', () {
      expect(
        formatSnapshotBody('{"status":"ok","db":"connected"}'),
        '{\n  "status": "ok",\n  "db": "connected"\n}',
      );
      expect(formatSnapshotBody('[1,2]'), '[\n  1,\n  2\n]');
    });

    test('keeps plain text and empty strings intact', () {
      expect(formatSnapshotBody('<html>503</html>'), '<html>503</html>');
      expect(formatSnapshotBody('   '), '');
    });
  });

  group('diffHeaders', () {
    test('detects unchanged, changed, added and removed headers', () {
      final result = diffHeaders(
        const {
          'content-type': 'application/json',
          'x-region': 'westeurope',
          'x-cache': 'HIT',
        },
        const {
          'Content-Type': 'application/json',
          'retry-after': '30',
          'x-cache': 'MISS',
        },
      );

      expect(result, const [
        HeaderDiffEntry(
          name: 'Content-Type',
          before: 'application/json',
          after: 'application/json',
          kind: HeaderDiffKind.unchanged,
        ),
        HeaderDiffEntry(
          name: 'retry-after',
          before: null,
          after: '30',
          kind: HeaderDiffKind.added,
        ),
        HeaderDiffEntry(
          name: 'x-cache',
          before: 'HIT',
          after: 'MISS',
          kind: HeaderDiffKind.changed,
        ),
        HeaderDiffEntry(
          name: 'x-region',
          before: 'westeurope',
          after: null,
          kind: HeaderDiffKind.removed,
        ),
      ]);
    });
  });

  group('diffLines', () {
    test('computes line-by-line additions and removals on pretty JSON', () {
      final before = formatSnapshotBody('{"status":"ok","db":"connected"}');
      final after = formatSnapshotBody(
        '{"status":"error","code":"DB_POOL_EXHAUSTED"}',
      );

      final lines = diffLines(before, after);

      expect(lines.first, const DiffLine(kind: DiffLineKind.unchanged, text: '{'));
      expect(lines.last, const DiffLine(kind: DiffLineKind.unchanged, text: '}'));
      expect(
        lines,
        containsAll([
          const DiffLine(
            kind: DiffLineKind.removed,
            text: '  "status": "ok",',
          ),
          const DiffLine(
            kind: DiffLineKind.added,
            text: '  "status": "error",',
          ),
          const DiffLine(
            kind: DiffLineKind.removed,
            text: '  "db": "connected"',
          ),
          const DiffLine(
            kind: DiffLineKind.added,
            text: '  "code": "DB_POOL_EXHAUSTED"',
          ),
        ]),
      );
    });

    test('handles empty sides cleanly', () {
      expect(diffLines('', ''), isEmpty);
      expect(
        diffLines('', 'a\nb'),
        const [
          DiffLine(kind: DiffLineKind.added, text: 'a'),
          DiffLine(kind: DiffLineKind.added, text: 'b'),
        ],
      );
      expect(
        diffLines('a', ''),
        const [DiffLine(kind: DiffLineKind.removed, text: 'a')],
      );
    });
  });
}
