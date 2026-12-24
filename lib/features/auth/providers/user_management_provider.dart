import 'package:flutter_riverpod/flutter_riverpod.dart';
import '../../../core/providers/repository_providers.dart';
import '../../../data/models/user_model.dart';

class UserManagementNotifier extends AsyncNotifier<List<UserModel>> {
  @override
  Future<List<UserModel>> build() async {
    return ref.read(userRepositoryProvider).getUsers();
  }

  Future<bool> updateUserRole(int userId, String newRole) async {
    try {
      final ok = await ref.read(userRepositoryProvider).updateUserRole(userId, newRole);
      if (ok) {
        state = AsyncData(await ref.read(userRepositoryProvider).getUsers());
        return true;
      }
      return false;
    } catch (_) {
      return false;
    }
  }

  Future<bool> deleteUser(int userId) async {
    try {
      final ok = await ref.read(userRepositoryProvider).deleteUser(userId);
      if (ok) {
        state = AsyncData(await ref.read(userRepositoryProvider).getUsers());
        return true;
      }
      return false;
    } catch (_) {
      return false;
    }
  }

  Future<void> refresh() async {
    state = const AsyncLoading();
    state = await AsyncValue.guard(
      () => ref.read(userRepositoryProvider).getUsers(),
    );
  }
}

final userManagementProvider = AsyncNotifierProvider<UserManagementNotifier, List<UserModel>>(() {
  return UserManagementNotifier();
});
