import 'package:yuzuy/features/teams/data/team_models.dart';

String roleLabel(TeamRole role) => switch (role) {
  TeamRole.admin => 'Administrador',
  TeamRole.member => 'Miembro',
};

String memberCountLabel(int count) =>
    count == 1 ? '1 miembro' : '$count miembros';
