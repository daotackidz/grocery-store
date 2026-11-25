import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';

import '../../core/auth.dart';
import '../../core/theme.dart';
import '../cart/cart_provider.dart';
import '../cart/cart_screen.dart';
import '../offline/catalog_controller.dart';
import '../offline/offline_lookup.dart' show formatClock;

class AccountScreen extends ConsumerWidget {
  const AccountScreen({super.key});

  static const _roles = {
    'SuperAdmin': 'Quản trị tối cao',
    'Admin': 'Quản trị cửa hàng',
    'Staff': 'Nhân viên',
  };

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final session = ref.watch(authProvider.select((s) => s.session));
    final settings = ref.watch(settingsProvider);
    final catalog = ref.watch(catalogProvider);
    final user = session?.user;
    final store = session?.store;
    final canSwitch =
        user?.isAdmin == true &&
        (ref.watch(meProvider).value?.stores.length ?? 0) > 1;

    return RefreshIndicator(
      onRefresh: () => ref.read(catalogProvider.notifier).sync(),
      child: ListView(
        physics: const AlwaysScrollableScrollPhysics(),
        padding: const EdgeInsets.all(AppSpacing.lg),
        children: [
          Card(
            child: Column(
              children: [
                ListTile(
                  key: const Key('account_name'),
                  title: Text(user?.fullName ?? ''),
                  subtitle: Text(_roles[user?.role] ?? user?.role ?? ''),
                ),
                ListTile(
                  key: const Key('account_store'),
                  title: Text(store?.name ?? ''),
                  subtitle: Text(store?.storeCode ?? ''),
                  trailing: canSwitch
                      ? TextButton(
                          key: const Key('account_switch_store'),
                          onPressed: () => context.push('/stores'),
                          child: const Text('Đổi cửa hàng'),
                        )
                      : null,
                ),
              ],
            ),
          ),
          const SizedBox(height: AppSpacing.lg),
          Card(
            child: ListTile(
              key: const Key('offline_data'),
              leading: const Icon(Icons.cloud_download_outlined),
              title: Text(
                catalog.syncedAt == null
                    ? 'Dữ liệu offline: Chưa tải'
                    : 'Dữ liệu offline: Đã tải ${catalog.count} sản phẩm, '
                          'cập nhật ${formatClock(catalog.syncedAt!)}',
              ),
              subtitle: catalog.failed
                  ? const Text('Đồng bộ lỗi, vẫn dùng dữ liệu cũ')
                  : null,
              trailing: catalog.syncing
                  ? const SizedBox(
                      width: 24,
                      height: 24,
                      child: CircularProgressIndicator(strokeWidth: 2),
                    )
                  : TextButton(
                      key: const Key('sync_now'),
                      onPressed: () =>
                          ref.read(catalogProvider.notifier).sync(),
                      child: const Text('Đồng bộ ngay'),
                    ),
            ),
          ),
          const SizedBox(height: AppSpacing.lg),
          Card(
            child: Column(
              children: [
                ListTile(
                  key: const Key('account_change_password'),
                  leading: const Icon(Icons.lock_outline),
                  title: const Text('Đổi mật khẩu'),
                  trailing: const Icon(Icons.chevron_right),
                  onTap: () => context.push('/change-password'),
                ),
                SwitchListTile(
                  key: const Key('toggle_sound'),
                  title: const Text('Âm báo khi quét'),
                  value: settings.sound,
                  onChanged: ref.read(settingsProvider.notifier).setSound,
                ),
                SwitchListTile(
                  key: const Key('toggle_haptic'),
                  title: const Text('Rung khi quét'),
                  value: settings.haptic,
                  onChanged: ref.read(settingsProvider.notifier).setHaptic,
                ),
              ],
            ),
          ),
          const SizedBox(height: AppSpacing.lg),
          OutlinedButton.icon(
            key: const Key('account_logout'),
            icon: const Icon(Icons.logout),
            label: const Text('Đăng xuất'),
            onPressed: () async {
              if (!await confirmDiscardCart(
                context,
                ref,
                'Đăng xuất sẽ xóa giỏ hàng chưa thanh toán.',
              )) {
                return;
              }
              await ref.read(cartProvider.notifier).clear();
              await ref.read(authProvider.notifier).logout();
            },
          ),
        ],
      ),
    );
  }
}
