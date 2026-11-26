import 'dart:typed_data';

import 'package:dio/dio.dart';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../core/auth.dart';
import '../offline/offline_state.dart';

/// Đệm ảnh chỉ trong RAM (GĐ9), không ghi đĩa. Khóa: đường dẫn tương đối (ổ đĩa, có `v=`)
/// hoặc URL blob bỏ query (Azure; query SAS đổi mỗi khung hạn). Xóa khi đăng xuất/đổi cửa hàng.
class ImageCache2 {
  static const _max = 200;
  static final _map = <String, Uint8List>{};
  static String keyOf(String url) =>
      url.startsWith('http') ? url.split('?').first : url;

  static Uint8List? get(String url) {
    final k = keyOf(url);
    final v = _map.remove(k);
    if (v != null) _map[k] = v;
    return v;
  }

  static void put(String url, Uint8List b) {
    _map[keyOf(url)] = b;
    if (_map.length > _max) _map.remove(_map.keys.first);
  }

  static void clear() => _map.clear();
  static int get length => _map.length;
}

/// Client trần (không Authorization) để tải blob qua link SAS; Azure từ chối header lạ.
final blobClientProvider = Provider<Dio>((ref) => Dio());

/// Ô ảnh sản phẩm (03 mục 3.3). Link tuyệt đối (SAS, chế độ Azure) tải bằng client trần,
/// đường dẫn tương đối (ổ đĩa) tải qua Dio kèm token; cả hai đệm RAM theo khóa.
class ProductImage extends ConsumerStatefulWidget {
  const ProductImage({
    super.key,
    required this.url,
    this.size = 48,
    this.productId,
    this.unavailable = false,
  });
  final String? url;
  final double size;
  final int? productId;

  /// Cờ `imageUnavailable` từ API: có ảnh nhưng kho không còn bật.
  final bool unavailable;

  @override
  ConsumerState<ProductImage> createState() => _ProductImageState();
}

class _ProductImageState extends ConsumerState<ProductImage> {
  Uint8List? _bytes;
  String? _url;
  bool _failed = false;
  bool _refreshed = false;

  bool get _absolute => _url != null && _url!.startsWith('http');
  bool get _large => widget.size >= 120;

  @override
  void initState() {
    super.initState();
    _url = widget.url;
    _failed = widget.unavailable;
    if (!ref.read(offlineProvider)) _load();
  }

  @override
  void didUpdateWidget(ProductImage old) {
    super.didUpdateWidget(old);
    if (old.url != widget.url || old.unavailable != widget.unavailable) {
      _url = widget.url;
      _bytes = null;
      _failed = widget.unavailable;
      _refreshed = false;
      if (!ref.read(offlineProvider)) _load();
    }
  }

  Future<void> _load() async {
    final url = _url;
    if (url == null || _failed) return;
    final cached = ImageCache2.get(url);
    if (cached != null) {
      if (mounted) setState(() => _bytes = cached);
      return;
    }
    try {
      final client = _absolute
          ? ref.read(blobClientProvider)
          : ref.read(apiProvider);
      final res = await client.get<List<int>>(
        url,
        options: Options(responseType: ResponseType.bytes),
      );
      final b = Uint8List.fromList(res.data!);
      if (b.isEmpty) throw StateError('empty');
      ImageCache2.put(url, b);
      if (mounted && _url == url) setState(() => _bytes = b);
    } catch (e) {
      if (!mounted || _url != url) return;
      final status = e is DioException ? e.response?.statusCode : null;
      if (_absolute && status != 404 && !_refreshed) {
        _refreshLink();
      } else {
        setState(() => _failed = true);
      }
    }
  }

  Future<void> _refreshLink() async {
    _refreshed = true;
    final id = widget.productId;
    if (id == null) {
      if (mounted) setState(() => _failed = true);
      return;
    }
    try {
      final res = await ref
          .read(apiProvider)
          .get<Map<String, dynamic>>('/api/products/$id/image/link');
      final j = res.data!;
      final next = (_large ? j['imageUrl'] : j['thumbUrl']) as String?;
      if (!mounted) return;
      if (next == null) {
        setState(() => _failed = true);
        return;
      }
      setState(() {
        _url = next;
        _failed = false;
      });
      _load();
    } catch (_) {
      if (mounted) setState(() => _failed = true);
    }
  }

  Future<void> _retry() async {
    if (ref.read(offlineProvider)) return;
    setState(() {
      _failed = false;
      _refreshed = false;
      _bytes = null;
    });
    if (widget.productId != null) {
      await _refreshLink();
    } else {
      _load();
    }
  }

  @override
  Widget build(BuildContext context) {
    final offline = ref.watch(offlineProvider);
    ref.listen<bool>(offlineProvider, (prev, now) {
      if (prev == true && !now && _url != null) {
        setState(() {
          _failed = widget.unavailable;
          _refreshed = false;
        });
        _load();
      }
    });
    final cs = Theme.of(context).colorScheme;
    final s = widget.size;
    Widget child;
    if (_url == null && !_failed) {
      child = _placeholder(cs, s, unavailable: false);
    } else if (_failed || offline) {
      child = _placeholder(cs, s, unavailable: true);
    } else if (_bytes != null) {
      child = Image.memory(
        _bytes!,
        key: const Key('product_image'),
        width: s,
        height: s,
        fit: BoxFit.cover,
        errorBuilder: (_, _, _) => _placeholder(cs, s, unavailable: true),
      );
    } else {
      child = _skeleton(cs, s);
    }
    child = ClipRRect(borderRadius: BorderRadius.circular(8), child: child);
    if (_large && _failed && !offline) {
      child = GestureDetector(
        key: const Key('product_image_retry'),
        onTap: _retry,
        child: child,
      );
    }
    return child;
  }

  Widget _skeleton(ColorScheme cs, double s) => Semantics(
    label: 'Đang tải ảnh',
    child: Container(
      key: const Key('product_image_loading'),
      width: s,
      height: s,
      color: cs.surfaceContainerHighest,
    ),
  );

  Widget _placeholder(ColorScheme cs, double s, {required bool unavailable}) {
    final label = unavailable ? 'Không có ảnh' : 'Chưa có ảnh';
    final fg = cs.onSurfaceVariant;
    return Semantics(
      label: label,
      excludeSemantics: true,
      child: Container(
        key: Key(
          unavailable
              ? 'product_image_unavailable'
              : 'product_image_placeholder',
        ),
        width: s,
        height: s,
        padding: const EdgeInsets.all(2),
        decoration: BoxDecoration(
          color: cs.surfaceContainerHighest,
          border: Border.all(
            color: unavailable ? const Color(0xFFB0AEA5) : cs.outlineVariant,
          ),
        ),
        child: Column(
          mainAxisAlignment: MainAxisAlignment.center,
          children: [
            Icon(
              unavailable ? Icons.cloud_off_rounded : Icons.image_rounded,
              size: s >= 96 ? 32 : 16,
              color: fg,
            ),
            Text(
              label,
              textAlign: TextAlign.center,
              maxLines: s >= 96 ? 1 : 2,
              style: TextStyle(
                fontSize: s >= 96 ? 12 : 10,
                height: 1.1,
                color: fg,
              ),
            ),
          ],
        ),
      ),
    );
  }
}
