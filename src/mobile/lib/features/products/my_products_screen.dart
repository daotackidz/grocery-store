import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';
import 'product_image.dart';

import '../../core/api_client.dart';
import '../../core/models.dart';
import '../../core/theme.dart';
import 'approval_badge.dart';
import 'product_api.dart';

/// A15: sản phẩm tôi đã tạo.
class MyProductsScreen extends ConsumerStatefulWidget {
  const MyProductsScreen({super.key});

  @override
  ConsumerState<MyProductsScreen> createState() => _MyProductsScreenState();
}

class _MyProductsScreenState extends ConsumerState<MyProductsScreen> {
  final List<Product> _items = [];
  String? _filter, _error;
  bool _loading = true;

  static const _filters = [
    (null, 'Tất cả'),
    ('Pending', 'Chờ duyệt'),
    ('Approved', 'Đã duyệt'),
    ('Rejected', 'Bị từ chối'),
  ];

  @override
  void initState() {
    super.initState();
    Future.microtask(_load);
  }

  Future<void> _load() async {
    setState(() {
      _loading = true;
      _error = null;
      _items.clear();
    });
    try {
      final api = ref.read(productApiProvider);
      var page = 1, total = 1;
      while (page <= total) {
        final r = await api.mine(page: page);
        if (!mounted) return;
        _items.addAll(r.items);
        total = r.totalPages;
        page++;
      }
    } on ApiException catch (e) {
      _error = friendlyError(e);
    }
    if (mounted) setState(() => _loading = false);
  }

  Future<void> _edit(Product p) async {
    final saved = await context.push<bool>(
      '/products/form',
      extra: {'product': p},
    );
    if (saved == true) _load();
  }

  @override
  Widget build(BuildContext context) {
    final cs = Theme.of(context).colorScheme;
    final shown = [
      for (final p in _items)
        if (_filter == null || p.approvalStatus == _filter) p,
    ];
    Widget body;
    if (_loading) {
      body = const Center(child: CircularProgressIndicator());
    } else if (_error != null) {
      body = Center(
        child: Column(
          mainAxisSize: MainAxisSize.min,
          children: [
            Text(_error!, style: TextStyle(color: cs.error)),
            TextButton(
              key: const Key('mine_retry'),
              onPressed: _load,
              child: const Text('Thử lại'),
            ),
          ],
        ),
      );
    } else if (shown.isEmpty) {
      body = const Center(
        key: Key('mine_empty'),
        child: Text('Bạn chưa tạo sản phẩm nào'),
      );
    } else {
      body = ListView(
        children: [
          for (final p in shown)
            ListTile(
              key: Key('mine_row_${p.id}'),
              leading: ProductImage(
                url: p.thumbUrl,
                productId: p.id,
                unavailable: p.imageUnavailable,
              ),
              title: Text(p.name),
              isThreeLine: p.approvalStatus == 'Rejected',
              subtitle: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Text('${p.code} · ${formatVnd(p.salePrice)}'),
                  if (p.approvalStatus == 'Rejected')
                    Text(
                      'Bị từ chối: ${p.rejectReason ?? ''}',
                      key: Key('mine_reason_${p.id}'),
                      style: TextStyle(color: cs.error),
                    ),
                ],
              ),
              trailing: ApprovalBadge(status: p.approvalStatus),
              onTap: p.approvalStatus == 'Pending' ? () => _edit(p) : null,
            ),
        ],
      );
    }
    return Scaffold(
      appBar: AppBar(title: const Text('Sản phẩm tôi đã tạo')),
      body: Column(
        children: [
          SizedBox(
            height: 48,
            child: ListView(
              scrollDirection: Axis.horizontal,
              padding: const EdgeInsets.symmetric(
                horizontal: AppSpacing.lg,
                vertical: 4,
              ),
              children: [
                for (final f in _filters)
                  Padding(
                    padding: const EdgeInsets.only(right: AppSpacing.sm),
                    child: ChoiceChip(
                      key: Key('mine_filter_${f.$1 ?? 'all'}'),
                      label: Text(f.$2),
                      selected: _filter == f.$1,
                      onSelected: (_) => setState(() => _filter = f.$1),
                    ),
                  ),
              ],
            ),
          ),
          Expanded(child: body),
        ],
      ),
    );
  }
}
