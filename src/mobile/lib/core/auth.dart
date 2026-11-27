import 'dart:async';

import 'package:dio/dio.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:shared_preferences/shared_preferences.dart';

import '../features/offline/offline_state.dart';
import '../features/products/product_image.dart' show ImageCache2;
import 'api_client.dart';
import 'models.dart';
import 'remember_store.dart';
import 'token_store.dart';

final tokenStoreProvider = Provider<TokenStore>((ref) => SecureTokenStore());
final rememberStoreProvider = Provider<RememberStore>(
  (ref) => SecureRememberStore(),
);

final apiProvider = Provider<Dio>((ref) {
  final auth = ref.read(authProvider.notifier);
  return createApiClient(
    tokens: ref.watch(tokenStoreProvider),
    onRefreshed: auth.setSession,
    onSessionExpired: () =>
        auth.expire('Phiên đã hết hạn, vui lòng đăng nhập lại.'),
  );
});

class AuthState {
  const AuthState({this.restored = false, this.session, this.notice});
  final bool restored;
  final AuthSession? session;
  final String? notice;
}

class AuthNotifier extends Notifier<AuthState> {
  @override
  AuthState build() {
    Future.microtask(_restore);
    return const AuthState();
  }

  Dio get _api => ref.read(apiProvider);
  TokenStore get _tokens => ref.read(tokenStoreProvider);

  Future<void> _restore() async {
    final refresh = await _tokens.readRefresh();
    if (refresh == null) {
      state = const AuthState(restored: true);
      return;
    }
    try {
      final res = await _api.post<Map<String, dynamic>>(
        '/api/auth/refresh',
        data: {'refreshToken': refresh},
      );
      await setSession(AuthSession.fromJson(res.data!));
    } on DioException catch (e) {
      // Mất mạng/5xx lúc mở app thì giữ token (BR-68).
      final status = e.response?.statusCode;
      final unreachable = e.response == null || (status ?? 0) >= 500;
      if (!unreachable) await _tokens.clear();
      final offline = unreachable
          ? await loadOfflineSession(refreshToken: refresh)
          : null;
      if (offline != null) {
        // Vào thẳng màn Quét ở chế độ offline với phiên đã lưu (BR-64).
        ref.read(offlineProvider.notifier).setOffline(true);
        state = AuthState(restored: true, session: offline);
      } else {
        state = const AuthState(restored: true);
      }
    }
  }

  Future<void> setSession(AuthSession s) async {
    final prev = state.session;
    if (prev?.store?.id != s.store?.id || prev?.user.id != s.user.id) {
      ImageCache2.clear();
    }
    await _tokens.save(s.accessToken, s.refreshToken);
    state = AuthState(restored: true, session: s);
    unawaited(saveOfflineSession(s));
  }

  void expire(String notice) {
    if (state.session == null) return;
    ImageCache2.clear();
    state = AuthState(restored: true, notice: notice);
  }

  Future<void> login(String username, String password) async {
    try {
      final res = await _api.post<Map<String, dynamic>>(
        '/api/auth/login',
        data: {'username': username, 'password': password},
      );
      await setSession(AuthSession.fromJson(res.data!));
    } catch (e) {
      throw ApiException.from(e);
    }
  }

  Future<void> selectStore(int storeId) async {
    try {
      final res = await _api.post<Map<String, dynamic>>(
        '/api/auth/select-store',
        data: {'storeId': storeId, 'refreshToken': state.session?.refreshToken},
      );
      await setSession(AuthSession.fromJson(res.data!));
    } catch (e) {
      throw ApiException.from(e);
    }
  }

  /// Theo contract 04 (T-206): đổi mật khẩu làm lệch token_version nên cần đăng nhập lại
  /// trừ khi server trả AuthResponse mới.
  Future<void> changePassword(
    String current,
    String next,
    String confirm,
  ) async {
    try {
      final res = await _api.post<dynamic>(
        '/api/account/change-password',
        data: {
          'currentPassword': current,
          'newPassword': next,
          'confirmPassword': confirm,
        },
      );
      try {
        await ref.read(rememberStoreProvider).updatePassword(next);
      } catch (_) {}
      final d = res.data;
      if (d is Map<String, dynamic> && d['accessToken'] != null) {
        await setSession(AuthSession.fromJson(d));
      } else {
        await _tokens.clear();
        expire('Đã đổi mật khẩu, vui lòng đăng nhập lại.');
      }
    } catch (e) {
      throw ApiException.from(e);
    }
  }

  Future<void> logout() async {
    final refresh = await _tokens.readRefresh();
    final access = await _tokens.readAccess();
    ImageCache2.clear();
    // Xóa phiên trước để không còn request nào (vd. /api/me) chạy với token đã thu hồi.
    state = const AuthState(restored: true);
    await _tokens.clear();
    try {
      if (refresh != null) {
        await _api.post<void>(
          '/api/auth/logout',
          data: {'refreshToken': refresh},
          options: Options(headers: {'Authorization': 'Bearer $access'}),
        );
      }
    } catch (_) {}
  }
}

final authProvider = NotifierProvider<AuthNotifier, AuthState>(
  AuthNotifier.new,
);

final meProvider = FutureProvider.autoDispose<MeResponse>((ref) async {
  ref.watch(authProvider.select((s) => s.session?.store?.id));
  ref.watch(authProvider.select((s) => s.session?.user.id));
  if (ref.read(authProvider).session == null) {
    return MeResponse(lastStoreId: null, stores: const []);
  }
  try {
    final res = await ref
        .read(apiProvider)
        .get<Map<String, dynamic>>('/api/me');
    return MeResponse.fromJson(res.data!);
  } catch (e) {
    throw ApiException.from(e);
  }
});

class SettingsState {
  const SettingsState({this.sound = true, this.haptic = true});
  final bool sound, haptic;
}

class SettingsNotifier extends Notifier<SettingsState> {
  @override
  SettingsState build() {
    Future.microtask(() async {
      final p = await SharedPreferences.getInstance();
      state = SettingsState(
        sound: p.getBool('scan_sound') ?? true,
        haptic: p.getBool('scan_haptic') ?? true,
      );
    });
    return const SettingsState();
  }

  Future<void> setSound(bool v) async {
    state = SettingsState(sound: v, haptic: state.haptic);
    (await SharedPreferences.getInstance()).setBool('scan_sound', v);
  }

  Future<void> setHaptic(bool v) async {
    state = SettingsState(sound: state.sound, haptic: v);
    (await SharedPreferences.getInstance()).setBool('scan_haptic', v);
  }
}

final settingsProvider = NotifierProvider<SettingsNotifier, SettingsState>(
  SettingsNotifier.new,
);
