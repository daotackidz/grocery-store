import 'dart:async';

import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../core/auth.dart';
import '../../core/models.dart';
import '../products/product_api.dart';
import '../scan/scan_logic.dart';
import 'catalog_store.dart';
import 'catalog_sync.dart';
import 'offline_lookup.dart';
import 'offline_state.dart';

final catalogStoreProvider = Provider<CatalogStore>(
  (_) => CatalogStore(FileCatalogStorage()),
);

final syncFetcherProvider = Provider<SyncFetcher>(
  (ref) => dioSyncFetcher(ref.watch(apiProvider)),
);

class CatalogState {
  const CatalogState({
    this.count = 0,
    this.syncedAt,
    this.syncing = false,
    this.failed = false,
  });
  final int count;
  final DateTime? syncedAt;
  final bool syncing, failed;
}

const resyncAfter = Duration(minutes: 15);

class CatalogController extends Notifier<CatalogState> {
  late final CatalogStore _store;
  late Future<void> _loaded;
  var _busy = false;

  @override
  CatalogState build() {
    _store = ref.read(catalogStoreProvider);
    _loaded = _store.load().then((_) => _publish());
    ref.listen(authProvider, _onAuth);
    ref.listen(offlineProvider, (p, n) {
      if (p == true && !n) unawaited(sync());
    });
    Future.microtask(() => _onAuth(null, ref.read(authProvider)));
    return const CatalogState();
  }

  void _publish({bool syncing = false, bool failed = false}) {
    state = CatalogState(
      count: _store.count,
      syncedAt: _store.data?.syncedAt,
      syncing: syncing,
      failed: failed,
    );
  }

  void _onAuth(AuthState? prev, AuthState next) {
    final s = next.session;
    if (next.restored && s == null) {
      unawaited(_wipe());
      return;
    }
    final id = s?.store?.id;
    if (s == null || id == null) return;
    if (s.requiresStoreSelection || s.user.mustChangePassword) return;
    if (prev?.session?.store?.id == id) return;
    unawaited(_enter(id));
  }

  /// Đăng xuất, đổi cửa hàng, phiên bị thu hồi: xóa kho (BR-65).
  Future<void> _wipe() async {
    await _loaded;
    await _store.clear();
    await clearOfflineSession();
    _publish();
  }

  Future<void> _enter(int storeId) async {
    await _loaded;
    if (_store.data != null && _store.data!.storeId != storeId) {
      await _store.clear();
      _publish();
    }
    if (!ref.read(offlineProvider)) await sync();
  }

  /// Đồng bộ toàn bộ/gia tăng. Lỗi giữa chừng thì giữ nguyên dữ liệu cũ.
  Future<void> sync() async {
    final id = ref.read(authProvider).session?.store?.id;
    if (_busy || id == null) return;
    _busy = true;
    await _loaded;
    _publish(syncing: true);
    try {
      final d = await fetchCatalog(
        fetch: ref.read(syncFetcherProvider),
        storeId: id,
        now: ref.read(clockProvider)(),
        current: _store.data,
      );
      if (ref.read(authProvider).session?.store?.id != id) {
        _publish();
        return;
      }
      await _store.replace(d);
      _publish();
      ref.read(offlineProvider.notifier).setOffline(false);
    } catch (_) {
      _publish(failed: true);
    } finally {
      _busy = false;
    }
  }

  /// Sau khi chính app tạo/sửa sản phẩm (BR-66).
  Future<void> syncAfterEdit() => sync();

  /// App về foreground: đồng bộ nếu lần cuối đã quá 15 phút.
  Future<void> onResumed() async {
    if (ref.read(offlineProvider)) {
      await ref.read(offlineProvider.notifier).probe();
      return;
    }
    final at = state.syncedAt;
    if (at == null || ref.read(clockProvider)().difference(at) > resyncAfter) {
      await sync();
    }
  }
}

final catalogProvider = NotifierProvider<CatalogController, CatalogState>(
  CatalogController.new,
);

/// Tra mã: online trước; mất mạng/quá 3 giây/5xx thì chuyển sang kho cục bộ.
class LookupService {
  LookupService(this._ref);
  final Ref _ref;

  CatalogStore get _store => _ref.read(catalogStoreProvider);

  Future<LookupResult> lookup(String q) async {
    if (_ref.read(offlineProvider) && _store.data != null) return _local(q);
    final r = await _ref.read(productApiProvider).lookup(q);
    if (r.kind == LookupKind.network && _store.data != null) {
      _ref.read(offlineProvider.notifier).setOffline(true);
      return _local(q);
    }
    return r;
  }

  LookupResult _local(String q) {
    final d = _store.data!;
    if (offlineAge(d.syncedAt, _ref.read(clockProvider)()) ==
        OfflineAge.blocked) {
      return const LookupResult(
        LookupKind.error,
        message: offlineBlockedMessage,
        offline: true,
      );
    }
    final code = _ref.read(authProvider).session?.store?.storeCode ?? '';
    return offlineLookup(_store, q, storeCode: code);
  }

  /// Tìm theo tên không dấu trên kho cục bộ (A05 khi offline).
  List<Product> searchByName(String q) =>
      _store.searchName(q).map(offlineProduct).toList();
}

final lookupServiceProvider = Provider<LookupService>(LookupService.new);
