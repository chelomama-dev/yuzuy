import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';
import 'package:yuzuy/core/auth/auth_state.dart';
import 'package:yuzuy/core/routing/routes.dart';
import 'package:yuzuy/features/teams/presentation/teams_providers.dart';

/// Waits for the teams, then opens [path] in the active one, like the web app
/// does with links that carry no `teamId`.
class WebLinkScreen extends ConsumerStatefulWidget {
  const WebLinkScreen({required this.path, super.key});

  final String path;

  @override
  ConsumerState<WebLinkScreen> createState() => _WebLinkScreenState();
}

class _WebLinkScreenState extends ConsumerState<WebLinkScreen> {
  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) => _open());
  }

  Future<void> _open() async {
    try {
      // On a cold start the session is still being checked. Signed out, the
      // router goes to sign-in and comes back here afterwards.
      final status = await ref.read(authStateProvider.future);
      if (!mounted || status == AuthStatus.signedOut) return;
      await ref.read(meProvider.future);
    } on Object {
      // The dashboard shows the error and offers to retry.
    }
    if (!mounted) return;
    final team = ref.read(activeTeamProvider);
    context.go(
      team == null ? Routes.dashboard : '/teams/${team.teamId}${widget.path}',
    );
  }

  @override
  Widget build(BuildContext context) =>
      const Scaffold(body: Center(child: CircularProgressIndicator()));
}
