/// Pings success or failure depending on how the job ends. `--retry` rides out
/// a short network cut, which would otherwise become a false alert.
String pingCommand(String url) {
  const curl = 'curl -fsS -m 30 --retry 3 -X POST';
  // Not `job && ping || fail`: a ping that can't get through would then report
  // a failure.
  return 'if ./job.sh; then $curl $url; else $curl $url/fail; fi';
}
