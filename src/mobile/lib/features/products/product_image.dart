import 'dart:typed_data';

import 'package:dio/dio.dart';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../core/auth.dart';

/// Đệm ảnh trong bộ nhớ theo URL; URL có `v=` đổi khi thay ảnh nên không bao giờ cũ.
class ImageCache2 {
  static const _max = 200;
  static final _map = <String, Uint8List>{};
  static Uint8List? get(String url) {
    final v = _map.remove(url);
    if (v != null) _map[url] = v;
    return v;
  }

  static void put(String url, Uint8List b) {
    _map[url] = b;
    if (_map.length > _max) _map.remove(_map.keys.first);
  }

  static void clear() => _map.clear();
}

/// Ảnh sản phẩm tải qua client có token; null/lỗi thì hiện hình mẫu.
class ProductImage extends ConsumerStatefulWidget {
  const ProductImage({super.key, required this.url, this.size = 48});
  final String? url;
  final double size;

  @override
  ConsumerState<ProductImage> createState() => _ProductImageState();
}

class _ProductImageState extends ConsumerState<ProductImage> {
  Uint8List? _bytes;
  bool _failed = false;

  @override
  void initState() {
    super.initState();
    _load();
  }

  @override
  void didUpdateWidget(ProductImage old) {
    super.didUpdateWidget(old);
    if (old.url != widget.url) {
      _bytes = null;
      _failed = false;
      _load();
    }
  }

  Future<void> _load() async {
    final url = widget.url;
    if (url == null) return;
    final cached = ImageCache2.get(url);
    if (cached != null) {
      _bytes = cached;
      return;
    }
    try {
      final res = await ref
          .read(apiProvider)
          .get<List<int>>(
            url,
            options: Options(responseType: ResponseType.bytes),
          );
      final b = Uint8List.fromList(res.data!);
      if (b.isEmpty) throw StateError('empty');
      ImageCache2.put(url, b);
      if (mounted && widget.url == url) setState(() => _bytes = b);
    } catch (_) {
      if (mounted && widget.url == url) setState(() => _failed = true);
    }
  }

  @override
  Widget build(BuildContext context) {
    final cs = Theme.of(context).colorScheme;
    final s = widget.size;
    Widget child;
    if (_bytes != null && !_failed) {
      child = Image.memory(
        _bytes!,
        key: const Key('product_image'),
        width: s,
        height: s,
        fit: BoxFit.cover,
        errorBuilder: (_, _, _) => _placeholder(cs, s),
      );
    } else {
      child = _placeholder(cs, s);
    }
    return ClipRRect(borderRadius: BorderRadius.circular(8), child: child);
  }

  Widget _placeholder(ColorScheme cs, double s) => Container(
    key: const Key('product_image_placeholder'),
    width: s,
    height: s,
    color: cs.surfaceContainerHighest,
    child: Icon(
      Icons.image_outlined,
      size: s * 0.5,
      color: cs.onSurfaceVariant,
    ),
  );
}
