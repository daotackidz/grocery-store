import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';

import '../../core/api_client.dart';
import '../../core/auth.dart';
import '../../core/models.dart';
import '../../core/theme.dart';
import '../cart/cart_provider.dart';
import '../cart/cart_screen.dart';
import 'error_box.dart';

class StoreSelectScreen extends ConsumerStatefulWidget {
  const StoreSelectScreen({super.key});

  @override
  ConsumerState<StoreSelectScreen> createState() => _StoreSelectScreenState();
}

class _StoreSelectScreenState extends ConsumerState<StoreSelectScreen> {
  int? _selected;
  bool _busy = false;
  String? _error;

  Future<void> _enter(int id) async {
    final currentId = ref.read(authProvider).session?.store?.id;
    final switching = currentId != null && currentId != id;
    if (switching &&
        !await confirmDiscardCart(
          context,
          ref,
          'Đổi cửa hàng sẽ xóa giỏ hàng chưa thanh toán.',
        )) {
      return;
    }
    if (!mounted) return;
    setState(() {
      _busy = true;
      _error = null;
    });
    try {
      final router = GoRouter.of(context);
      await ref.read(authProvider.notifier).selectStore(id);
      if (switching) await ref.read(cartProvider.notifier).clear();
      router.go('/products');
    } on ApiException catch (e) {
      if (mounted) setState(() => _error = e.message);
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    final me = ref.watch(meProvider);
    final cs = Theme.of(context).colorScheme;
    final currentId = ref.watch(
      authProvider.select((s) => s.session?.store?.id),
    );
    final canBack = context.canPop();

    return Scaffold(
      appBar: AppBar(
        title: const Text('Chọn cửa hàng'),
        automaticallyImplyLeading: canBack,
        actions: [
          if (!canBack)
            TextButton(
              key: const Key('stores_logout'),
              onPressed: () async {
                await ref.read(cartProvider.notifier).clear();
                await ref.read(authProvider.notifier).logout();
              },
              child: const Text('Đăng xuất'),
            ),
        ],
      ),
      body: me.when(
        loading: () => const Center(child: CircularProgressIndicator()),
        error: (e, _) => Center(
          child: Column(
            mainAxisSize: MainAxisSize.min,
            children: [
              Text(ApiException.from(e).message),
              TextButton(
                key: const Key('stores_retry'),
                onPressed: () => ref.invalidate(meProvider),
                child: const Text('Thử lại'),
              ),
            ],
          ),
        ),
        data: (data) {
          final selected =
              _selected ??
              currentId ??
              data.lastStoreId ??
              data.stores.firstOrNull?.id;
          return Column(
            children: [
              Expanded(
                child: ListView.separated(
                  padding: const EdgeInsets.all(AppSpacing.lg),
                  itemCount: data.stores.length,
                  separatorBuilder: (_, _) =>
                      const SizedBox(height: AppSpacing.md),
                  itemBuilder: (_, i) {
                    final s = data.stores[i];
                    final isSel = s.id == selected;
                    return Card(
                      color: isSel ? cs.primaryContainer : null,
                      child: ListTile(
                        key: Key('store_tile_${s.id}'),
                        contentPadding: const EdgeInsets.symmetric(
                          horizontal: AppSpacing.lg,
                          vertical: AppSpacing.sm,
                        ),
                        leading: CircleAvatar(
                          radius: 8,
                          backgroundColor: parseHexColor(s.color),
                        ),
                        title: Text(s.name),
                        subtitle: Wrap(
                          spacing: 8,
                          crossAxisAlignment: WrapCrossAlignment.center,
                          children: [
                            Text(s.storeCode),
                            if (s.id == data.lastStoreId)
                              const _Tag('Dùng gần nhất'),
                            if (!s.isActive)
                              _Tag(
                                'Ngưng hoạt động',
                                color: cs.error,
                                bg: cs.errorContainer,
                              ),
                          ],
                        ),
                        trailing: isSel ? const Icon(Icons.check_circle) : null,
                        onTap: () => setState(() => _selected = s.id),
                      ),
                    );
                  },
                ),
              ),
              SafeArea(
                child: Padding(
                  padding: const EdgeInsets.all(AppSpacing.lg),
                  child: Column(
                    mainAxisSize: MainAxisSize.min,
                    children: [
                      if (_error != null) ErrorBox(message: _error!),
                      FilledButton(
                        key: const Key('stores_enter'),
                        style: FilledButton.styleFrom(
                          minimumSize: const Size.fromHeight(56),
                        ),
                        onPressed: (_busy || selected == null)
                            ? null
                            : () => _enter(selected),
                        child: _busy
                            ? const SizedBox(
                                width: 24,
                                height: 24,
                                child: CircularProgressIndicator(
                                  strokeWidth: 2,
                                ),
                              )
                            : const Text('Vào cửa hàng'),
                      ),
                    ],
                  ),
                ),
              ),
            ],
          );
        },
      ),
    );
  }
}

class _Tag extends StatelessWidget {
  const _Tag(this.text, {this.color, this.bg});
  final String text;
  final Color? color, bg;

  @override
  Widget build(BuildContext context) {
    final sem = Theme.of(context).extension<AppSemanticColors>()!;
    return Container(
      padding: const EdgeInsets.symmetric(horizontal: 8, vertical: 2),
      decoration: BoxDecoration(
        color: bg ?? sem.infoBg,
        borderRadius: BorderRadius.circular(6),
      ),
      child: Text(
        text,
        style: TextStyle(fontSize: 12, color: color ?? sem.info),
      ),
    );
  }
}
