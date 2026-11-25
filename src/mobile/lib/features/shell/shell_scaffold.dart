import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';

import '../../core/auth.dart';
import '../../core/models.dart';
import '../../core/theme.dart';

const _titles = ['Bán hàng', 'Sản phẩm', 'Hóa đơn', 'Tài khoản'];

class ShellScaffold extends ConsumerWidget {
  const ShellScaffold({super.key, required this.shell});
  final StatefulNavigationShell shell;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final session = ref.watch(authProvider.select((s) => s.session));
    final store = session?.store;
    final canSwitch =
        session?.user.isAdmin == true &&
        (ref.watch(meProvider).value?.stores.length ?? 0) > 1;
    final cs = Theme.of(context).colorScheme;
    final sem = Theme.of(context).extension<AppSemanticColors>();
    final title = _titles[shell.currentIndex];

    return Scaffold(
      appBar: AppBar(
        key: const Key('app_bar'),
        toolbarHeight: 64,
        title: InkWell(
          key: const Key('app_bar_store'),
          onTap: canSwitch ? () => context.push('/stores') : null,
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Text(
                store?.name ?? '',
                maxLines: 1,
                overflow: TextOverflow.ellipsis,
                style: Theme.of(context).textTheme.titleMedium,
              ),
              Text(
                '${store?.storeCode ?? ''} · $title',
                style: Theme.of(
                  context,
                ).textTheme.bodySmall?.copyWith(color: cs.onSurfaceVariant),
              ),
            ],
          ),
        ),
        actions: [
          if (canSwitch) const Icon(Icons.unfold_more),
          const SizedBox(width: 12),
        ],
        bottom: PreferredSize(
          preferredSize: const Size.fromHeight(3),
          child: Container(
            key: const Key('store_color_strip'),
            height: 3,
            color: parseHexColor(store?.color),
          ),
        ),
      ),
      body: Column(
        children: [
          if (store != null && !store.isActive)
            Container(
              width: double.infinity,
              color: sem?.warningBg,
              padding: const EdgeInsets.all(12),
              child: Text(
                'Cửa hàng đã ngưng hoạt động, chỉ xem',
                style: TextStyle(color: sem?.warning),
              ),
            ),
          Expanded(child: shell),
        ],
      ),
      bottomNavigationBar: NavigationBar(
        selectedIndex: shell.currentIndex,
        onDestinationSelected: (i) =>
            shell.goBranch(i, initialLocation: i == shell.currentIndex),
        destinations: const [
          NavigationDestination(
            key: Key('nav_sell'),
            icon: Icon(Icons.qr_code_scanner),
            label: 'Bán hàng',
          ),
          NavigationDestination(
            key: Key('nav_products'),
            icon: Icon(Icons.inventory_2_outlined),
            label: 'Sản phẩm',
          ),
          NavigationDestination(
            key: Key('nav_invoices'),
            icon: Icon(Icons.receipt_long_outlined),
            label: 'Hóa đơn',
          ),
          NavigationDestination(
            key: Key('nav_account'),
            icon: Icon(Icons.person_outline),
            label: 'Tài khoản',
          ),
        ],
      ),
    );
  }
}
