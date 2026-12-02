import 'dart:async';
import 'product_image.dart';

import 'package:dio/dio.dart';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';

import '../../core/api_client.dart';
import '../../core/auth.dart';
import '../../core/models.dart';
import '../../core/theme.dart';
import '../offline/offline_state.dart';
import '../scan/scan_logic.dart';
import 'approval_badge.dart';
import 'product_api.dart';
import 'product_info.dart';

class ProductsScreen extends ConsumerStatefulWidget {
  const ProductsScreen({super.key});

  @override
  ConsumerState<ProductsScreen> createState() => _ProductsScreenState();
}

class _ProductsScreenState extends ConsumerState<ProductsScreen> {
  final _search = TextEditingController();
  Timer? _debounce;
  CancelToken? _cancel;
  int? _categoryId;
  final List<Product> _items = [];
  int _page = 0, _totalPages = 1;
  bool _loading = false;

  bool get _hasMore =>
      _items.isNotEmpty && _page < _totalPages && _error == null;
  String? _error;

  @override
  void initState() {
    super.initState();
    // Lấy lại quyền mới nhất khi mở màn (UC18-1).
    Future.microtask(() {
      ref.invalidate(meProvider);
      _load(reset: true);
    });
  }

  @override
  void dispose() {
    _debounce?.cancel();
    _cancel?.cancel();
    _search.dispose();
    super.dispose();
  }

  Future<void> _load({bool reset = false}) async {
    if (reset) {
      _cancel?.cancel();
    } else if (_loading || _page >= _totalPages) {
      return;
    }
    final token = _cancel = CancelToken();
    setState(() {
      _loading = true;
      _error = null;
      if (reset) {
        _items.clear();
        _page = 0;
        _totalPages = 1;
      }
    });
    try {
      final q = _search.text.trim();
      if (reset && q.isNotEmpty) {
        // Mã tem/mã vạch do API tra chính xác trước khi tìm theo tên.
        final r = await ref.read(productApiProvider).lookup(q);
        if (!mounted || token.isCancelled) return;
        if (r.kind == LookupKind.found) {
          setState(() {
            _items.add(r.product!);
            _page = 1;
            _totalPages = 1;
            _loading = false;
          });
          return;
        }
      }
      final p = await ref
          .read(productApiProvider)
          .list(
            search: _search.text.trim(),
            categoryId: _categoryId,
            page: _page + 1,
            cancelToken: token,
          );
      if (!mounted || token.isCancelled) return;
      setState(() {
        _items.addAll(p.items);
        _page = p.page;
        _totalPages = p.totalPages;
      });
    } on DioException {
      // Request cũ bị hủy khi gõ tiếp; request mới tự cập nhật trạng thái.
      return;
    } on ApiException catch (e) {
      if (e.status == 403) ref.invalidate(meProvider);
      if (mounted && !token.isCancelled) {
        setState(() => _error = friendlyError(e));
      }
    }
    if (mounted && !token.isCancelled) setState(() => _loading = false);
  }

  Future<void> _openForm([Product? p]) async {
    final saved = await context.push<bool>(
      '/products/form',
      extra: p == null ? null : {'product': p},
    );
    if (saved == true) _load(reset: true);
  }

  void _showDetail(Product p) {
    showModalBottomSheet<void>(
      context: context,
      isScrollControlled: true,
      showDragHandle: true,
      builder: (ctx) => SafeArea(
        child: SingleChildScrollView(
          child: Padding(
            padding: const EdgeInsets.all(AppSpacing.lg),
            child: Consumer(
              builder: (_, ref, _) => Column(
                mainAxisSize: MainAxisSize.min,
                crossAxisAlignment: CrossAxisAlignment.stretch,
                children: [
                  ProductInfo(product: p, expiryLabel: 'Hạn sử dụng'),
                  if (ref.watch(canManageProductsProvider)) ...[
                    const SizedBox(height: AppSpacing.lg),
                    FilledButton(
                      key: const Key('edit_product'),
                      onPressed: ref.watch(offlineProvider)
                          ? null
                          : () {
                              Navigator.pop(ctx);
                              _openForm(p);
                            },
                      child: Text(
                        ref.watch(offlineProvider) ? 'Cần kết nối mạng' : 'Sửa',
                      ),
                    ),
                  ],
                ],
              ),
            ),
          ),
        ),
      ),
    );
  }

  Widget _empty() {
    final q = _search.text.trim();
    if (q.isEmpty) {
      return const Center(
        key: Key('products_empty'),
        child: Text('Chưa có sản phẩm nào'),
      );
    }
    return Center(
      key: const Key('products_empty'),
      child: Column(
        mainAxisSize: MainAxisSize.min,
        children: [
          const Text('Không tìm thấy sản phẩm'),
          if (ref.watch(canManageProductsProvider)) ...[
            const SizedBox(height: AppSpacing.md),
            FilledButton(
              key: const Key('create_product'),
              onPressed: ref.watch(offlineProvider)
                  ? null
                  : () async {
                      final saved = await context.push<bool>(
                        '/products/form',
                        extra: isValidBarcode(q) ? {'barcode': q} : null,
                      );
                      if (saved == true) _load(reset: true);
                    },
              child: Text(
                ref.watch(offlineProvider)
                    ? 'Cần kết nối mạng'
                    : 'Tạo sản phẩm mới',
              ),
            ),
          ],
        ],
      ),
    );
  }

  @override
  Widget build(BuildContext context) {
    final canManage = ref.watch(canManageProductsProvider);
    final cats = ref.watch(categoriesProvider).value ?? const <IdName>[];
    final cs = Theme.of(context).colorScheme;
    return Scaffold(
      backgroundColor: Colors.transparent,
      floatingActionButton: canManage
          ? FloatingActionButton.extended(
              key: const Key('fab_add'),
              onPressed: ref.watch(offlineProvider) ? null : _openForm,
              icon: const Icon(Icons.add),
              label: Text(
                ref.watch(offlineProvider) ? 'Cần kết nối mạng' : 'Thêm',
              ),
            )
          : null,
      body: Column(
        children: [
          Padding(
            padding: const EdgeInsets.fromLTRB(
              AppSpacing.lg,
              AppSpacing.md,
              AppSpacing.lg,
              AppSpacing.sm,
            ),
            child: Row(
              children: [
                Expanded(
                  child: TextField(
                    key: const Key('product_search'),
                    controller: _search,
                    decoration: const InputDecoration(
                      hintText: 'Tìm theo tên, mã, barcode',
                      prefixIcon: Icon(Icons.search),
                    ),
                    onChanged: (_) {
                      _debounce?.cancel();
                      _debounce = Timer(
                        const Duration(milliseconds: 400),
                        () => _load(reset: true),
                      );
                    },
                  ),
                ),
                const SizedBox(width: AppSpacing.sm),
                IconButton.filledTonal(
                  key: const Key('scan_lookup'),
                  icon: const Icon(Icons.qr_code_scanner),
                  onPressed: () => context.push('/scan-lookup'),
                ),
              ],
            ),
          ),
          SizedBox(
            height: 48,
            child: ListView(
              scrollDirection: Axis.horizontal,
              padding: const EdgeInsets.symmetric(horizontal: AppSpacing.lg),
              children: [
                if (canManage && !ref.watch(isAdminProvider))
                  Padding(
                    padding: const EdgeInsets.only(right: AppSpacing.sm),
                    child: ActionChip(
                      key: const Key('chip_mine'),
                      label: const Text('Tôi đã tạo'),
                      onPressed: () => context.push('/products/mine'),
                    ),
                  ),
                for (final c in [IdName(id: 0, name: 'Tất cả'), ...cats])
                  Padding(
                    padding: const EdgeInsets.only(right: AppSpacing.sm),
                    child: ChoiceChip(
                      key: Key('cat_${c.id}'),
                      label: Text(c.name),
                      selected: (_categoryId ?? 0) == c.id,
                      onSelected: (_) {
                        _categoryId = c.id == 0 ? null : c.id;
                        _load(reset: true);
                      },
                    ),
                  ),
              ],
            ),
          ),
          if (_error != null)
            Padding(
              padding: const EdgeInsets.all(AppSpacing.lg),
              child: Row(
                children: [
                  Expanded(
                    child: Text(_error!, style: TextStyle(color: cs.error)),
                  ),
                  TextButton(
                    key: const Key('products_retry'),
                    onPressed: () => _load(reset: _items.isEmpty),
                    child: const Text('Thử lại'),
                  ),
                ],
              ),
            ),
          Expanded(
            child: _items.isEmpty && !_loading && _error == null
                ? _empty()
                : ListView.builder(
                    padding: const EdgeInsets.only(bottom: 88),
                    itemCount: _items.length + (_loading || _hasMore ? 1 : 0),
                    itemBuilder: (_, i) {
                      if (i == _items.length) {
                        if (!_loading) Future.microtask(_load);
                        return const Padding(
                          padding: EdgeInsets.all(AppSpacing.lg),
                          child: Center(child: CircularProgressIndicator()),
                        );
                      }
                      final p = _items[i];
                      return ListTile(
                        key: Key('product_row_${p.id}'),
                        leading: ProductImage(
                          url: p.thumbUrl,
                          productId: p.id,
                          unavailable: p.imageUnavailable,
                        ),
                        title: Text(p.name),
                        subtitle: Text(
                          '${p.code} · ${p.trackStock ? 'Tồn ${p.stockQty}' : 'Không theo dõi tồn'}'
                          '${formatExpiry(p.expiryDate) == null ? '' : ' · HSD ${formatExpiry(p.expiryDate)}'}',
                        ),
                        trailing: Column(
                          mainAxisSize: MainAxisSize.min,
                          crossAxisAlignment: CrossAxisAlignment.end,
                          children: [
                            Text(
                              formatVnd(p.salePrice),
                              style: const TextStyle(
                                fontWeight: FontWeight.w600,
                              ),
                            ),
                            if (p.approvalStatus == 'Pending')
                              const ApprovalBadge(status: 'Pending'),
                          ],
                        ),
                        onTap: () => _showDetail(p),
                      );
                    },
                  ),
          ),
        ],
      ),
    );
  }
}
