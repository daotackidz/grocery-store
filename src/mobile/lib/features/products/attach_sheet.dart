import 'dart:async';
import 'product_image.dart';

import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../core/api_client.dart';
import '../../core/models.dart';
import '../../core/theme.dart';
import 'product_api.dart';

/// A16: chọn sản phẩm chưa có barcode để gắn mã vừa quét. Trả về sản phẩm đã gắn.
Future<Product?> showAttachSheet(
  BuildContext context, {
  required String barcode,
  int? preselectId,
}) => showModalBottomSheet<Product>(
  context: context,
  isScrollControlled: true,
  showDragHandle: true,
  builder: (_) => AttachSheet(barcode: barcode, preselectId: preselectId),
);

class AttachSheet extends ConsumerStatefulWidget {
  const AttachSheet({super.key, required this.barcode, this.preselectId});
  final String barcode;
  final int? preselectId;

  @override
  ConsumerState<AttachSheet> createState() => _AttachSheetState();
}

class _AttachSheetState extends ConsumerState<AttachSheet> {
  List<Product>? _items;
  String? _error;
  bool _busy = false;
  Timer? _debounce;

  @override
  void initState() {
    super.initState();
    _load('');
  }

  @override
  void dispose() {
    _debounce?.cancel();
    super.dispose();
  }

  Future<void> _load(String q) async {
    try {
      final page = await ref.read(productApiProvider).list(search: q);
      if (mounted) {
        setState(() {
          _items = page.items;
          _error = null;
        });
      }
    } on ApiException catch (e) {
      if (mounted) setState(() => _error = friendlyError(e));
    }
  }

  Future<void> _choose(Product p) async {
    final ok = await showDialog<bool>(
      context: context,
      builder: (ctx) => AlertDialog(
        title: Text('Gắn mã ${widget.barcode} vào ${p.name}?'),
        actions: [
          TextButton(
            onPressed: () => Navigator.pop(ctx, false),
            child: const Text('Hủy'),
          ),
          FilledButton(
            key: const Key('attach_confirm'),
            onPressed: () => Navigator.pop(ctx, true),
            child: const Text('Gắn mã'),
          ),
        ],
      ),
    );
    if (ok != true || !mounted) return;
    setState(() {
      _busy = true;
      _error = null;
    });
    try {
      final r = await ref
          .read(productApiProvider)
          .attachBarcode(p.id, widget.barcode);
      if (mounted) Navigator.pop(context, r);
    } on ApiException catch (e) {
      if (mounted) setState(() => _error = friendlyError(e));
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    final cs = Theme.of(context).colorScheme;
    final items = _items;
    return Padding(
      padding: EdgeInsets.only(
        bottom: MediaQuery.of(context).viewInsets.bottom,
      ),
      child: SizedBox(
        height: MediaQuery.of(context).size.height * 0.7,
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            Padding(
              padding: const EdgeInsets.symmetric(horizontal: AppSpacing.lg),
              child: Text(
                'Gắn mã vừa quét vào sản phẩm',
                style: Theme.of(context).textTheme.titleMedium,
              ),
            ),
            Padding(
              padding: const EdgeInsets.all(AppSpacing.lg),
              child: Align(
                alignment: Alignment.centerLeft,
                child: Chip(
                  key: const Key('attach_code'),
                  label: Text(widget.barcode),
                ),
              ),
            ),
            Padding(
              padding: const EdgeInsets.symmetric(horizontal: AppSpacing.lg),
              child: TextField(
                key: const Key('attach_search'),
                decoration: const InputDecoration(
                  hintText: 'VD: Mì Hảo Hảo',
                  prefixIcon: Icon(Icons.search),
                ),
                onChanged: (v) {
                  _debounce?.cancel();
                  _debounce = Timer(
                    const Duration(milliseconds: 300),
                    () => _load(v.trim()),
                  );
                },
              ),
            ),
            if (_error != null)
              Padding(
                padding: const EdgeInsets.all(AppSpacing.lg),
                child: Text(
                  _error!,
                  key: const Key('attach_error'),
                  style: TextStyle(color: cs.error),
                ),
              ),
            Expanded(
              child: items == null
                  ? const Center(child: CircularProgressIndicator())
                  : ListView(
                      children: [
                        for (final p in items)
                          Opacity(
                            opacity: p.barcode == null ? 1 : 0.5,
                            child: ListTile(
                              key: Key('attach_item_${p.id}'),
                              selected: p.id == widget.preselectId,
                              enabled: p.barcode == null && !_busy,
                              leading: ProductImage(
                                url: p.thumbUrl,
                                productId: p.id,
                                unavailable: p.imageUnavailable,
                              ),
                              title: Text(p.name),
                              subtitle: Text(
                                p.barcode == null
                                    ? p.code
                                    : 'Đã có mã vạch, sửa trong Sửa sản phẩm',
                              ),
                              onTap: p.barcode == null
                                  ? () => _choose(p)
                                  : null,
                            ),
                          ),
                      ],
                    ),
            ),
          ],
        ),
      ),
    );
  }
}
