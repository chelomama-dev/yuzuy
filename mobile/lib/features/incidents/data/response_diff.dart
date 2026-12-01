import 'dart:convert';

import 'package:flutter/foundation.dart';

enum HeaderDiffKind { unchanged, added, removed, changed }

@immutable
class HeaderDiffEntry {
  const HeaderDiffEntry({
    required this.name,
    required this.before,
    required this.after,
    required this.kind,
  });

  final String name;
  final String? before;
  final String? after;
  final HeaderDiffKind kind;

  @override
  bool operator ==(Object other) =>
      other is HeaderDiffEntry &&
      other.name == name &&
      other.before == before &&
      other.after == after &&
      other.kind == kind;

  @override
  int get hashCode => Object.hash(name, before, after, kind);
}

enum DiffLineKind { unchanged, added, removed }

@immutable
class DiffLine {
  const DiffLine({required this.kind, required this.text});

  final DiffLineKind kind;
  final String text;

  @override
  bool operator ==(Object other) =>
      other is DiffLine && other.kind == kind && other.text == text;

  @override
  int get hashCode => Object.hash(kind, text);
}

/// Pretty-prints valid JSON objects/arrays so line diffs are readable.
String formatSnapshotBody(String body) {
  final trimmed = body.trim();
  if (trimmed.isEmpty) return '';
  try {
    final decoded = jsonDecode(trimmed);
    if (decoded is Map || decoded is List) {
      return const JsonEncoder.withIndent('  ').convert(decoded);
    }
  } on FormatException {
    // Plain text / HTML / non-JSON body: keep as-is.
  }
  return body;
}

/// Compares response headers case-insensitively, sorted by name.
List<HeaderDiffEntry> diffHeaders(
  Map<String, String> before,
  Map<String, String> after,
) {
  final beforeByKey = <String, MapEntry<String, String>>{
    for (final entry in before.entries) entry.key.toLowerCase(): entry,
  };
  final afterByKey = <String, MapEntry<String, String>>{
    for (final entry in after.entries) entry.key.toLowerCase(): entry,
  };

  final keys = {...beforeByKey.keys, ...afterByKey.keys}.toList()..sort();
  return [
    for (final key in keys) _compareHeader(beforeByKey[key], afterByKey[key]),
  ];
}

HeaderDiffEntry _compareHeader(
  MapEntry<String, String>? before,
  MapEntry<String, String>? after,
) {
  if (before == null && after != null) {
    return HeaderDiffEntry(
      name: after.key,
      before: null,
      after: after.value,
      kind: HeaderDiffKind.added,
    );
  }
  if (before != null && after == null) {
    return HeaderDiffEntry(
      name: before.key,
      before: before.value,
      after: null,
      kind: HeaderDiffKind.removed,
    );
  }
  final name = after!.key;
  final changed = before!.value != after.value;
  return HeaderDiffEntry(
    name: name,
    before: before.value,
    after: after.value,
    kind: changed ? HeaderDiffKind.changed : HeaderDiffKind.unchanged,
  );
}

/// Computes a line-by-line diff between [before] and [after].
List<DiffLine> diffLines(String before, String after) {
  final left = _splitLines(before);
  final right = _splitLines(after);
  if (left.isEmpty && right.isEmpty) return const [];
  if (left.isEmpty) {
    return [for (final line in right) DiffLine(kind: DiffLineKind.added, text: line)];
  }
  if (right.isEmpty) {
    return [for (final line in left) DiffLine(kind: DiffLineKind.removed, text: line)];
  }

  // Strip common prefix/suffix so small edits in large 16 KiB JSON bodies
  // still produce a fine-grained diff instead of hitting the quadratic guard.
  var prefixLen = 0;
  while (prefixLen < left.length &&
      prefixLen < right.length &&
      left[prefixLen] == right[prefixLen]) {
    prefixLen++;
  }

  var suffixLen = 0;
  while (suffixLen < left.length - prefixLen &&
      suffixLen < right.length - prefixLen &&
      left[left.length - 1 - suffixLen] ==
          right[right.length - 1 - suffixLen]) {
    suffixLen++;
  }

  final midLeft = left.sublist(prefixLen, left.length - suffixLen);
  final midRight = right.sublist(prefixLen, right.length - suffixLen);

  final result = <DiffLine>[
    for (var k = 0; k < prefixLen; k++)
      DiffLine(kind: DiffLineKind.unchanged, text: left[k]),
  ];

  if (midLeft.isEmpty && midRight.isEmpty) {
    // Identical bodies; suffixLen is 0 in this case.
    return result;
  }

  // Guard against quadratic memory on very large non-JSON payloads.
  if (midLeft.length * midRight.length > 250000) {
    for (final line in midLeft) {
      result.add(DiffLine(kind: DiffLineKind.removed, text: line));
    }
    for (final line in midRight) {
      result.add(DiffLine(kind: DiffLineKind.added, text: line));
    }
    for (var k = left.length - suffixLen; k < left.length; k++) {
      result.add(DiffLine(kind: DiffLineKind.unchanged, text: left[k]));
    }
    return result;
  }

  final rows = midLeft.length + 1;
  final cols = midRight.length + 1;
  final dp = List.generate(rows, (_) => List<int>.filled(cols, 0));

  for (var i = midLeft.length - 1; i >= 0; i--) {
    for (var j = midRight.length - 1; j >= 0; j--) {
      if (midLeft[i] == midRight[j]) {
        dp[i][j] = dp[i + 1][j + 1] + 1;
      } else {
        final down = dp[i + 1][j];
        final across = dp[i][j + 1];
        dp[i][j] = down >= across ? down : across;
      }
    }
  }

  var i = 0;
  var j = 0;
  while (i < midLeft.length && j < midRight.length) {
    if (midLeft[i] == midRight[j]) {
      result.add(DiffLine(kind: DiffLineKind.unchanged, text: midLeft[i]));
      i++;
      j++;
    } else if (dp[i + 1][j] >= dp[i][j + 1]) {
      result.add(DiffLine(kind: DiffLineKind.removed, text: midLeft[i]));
      i++;
    } else {
      result.add(DiffLine(kind: DiffLineKind.added, text: midRight[j]));
      j++;
    }
  }
  while (i < midLeft.length) {
    result.add(DiffLine(kind: DiffLineKind.removed, text: midLeft[i++]));
  }
  while (j < midRight.length) {
    result.add(DiffLine(kind: DiffLineKind.added, text: midRight[j++]));
  }
  for (var k = left.length - suffixLen; k < left.length; k++) {
    result.add(DiffLine(kind: DiffLineKind.unchanged, text: left[k]));
  }
  return result;
}

List<String> _splitLines(String text) {
  if (text.isEmpty) return const [];
  return text.replaceAll('\r\n', '\n').split('\n');
}
