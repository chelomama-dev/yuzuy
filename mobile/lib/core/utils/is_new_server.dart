/// Whether the scheme, host or port changes: the API then deletes the stored
/// headers and body (docs/api.md). False while [url] is incomplete.
bool isNewServer(String savedUrl, String url) {
  final saved = Uri.tryParse(savedUrl.trim());
  final next = Uri.tryParse(url.trim());
  if (saved == null || next == null || next.host.isEmpty) return false;
  return saved.scheme != next.scheme ||
      saved.host != next.host ||
      saved.port != next.port;
}
