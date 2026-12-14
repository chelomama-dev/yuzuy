import 'package:yuzuy/features/teams/data/team_models.dart';
import 'package:yuzuy/l10n/app_localizations.dart';

String roleLabel(AppLocalizations l10n, TeamRole role) => switch (role) {
  TeamRole.admin => l10n.roleAdmin,
  TeamRole.member => l10n.roleMember,
};

String memberCountLabel(AppLocalizations l10n, int count) =>
    l10n.memberCount(count);
