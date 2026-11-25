import 'dart:async';
import 'dart:convert';

import 'package:dio/dio.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:shared_preferences/shared_preferences.dart';

import '../../core/api_client.dart';
import '../../core/auth.dart';
import '../../core/models.dart';
import 'offline_lookup.dart';

const _sessionKey = 'offline_session';

/// Lưu người dùng + cửa hàng để mở app khi mất mạng vẫn vào thẳng màn Quét (BR-64).
Future<void> saveOfflineSession(AuthSession s) async {
  try {
    final p = await SharedPreferences.getInstance();
    if (s.store == null || s.user.mustChangePassword) return;
    await p.setString(
      _sessionKey,
      jsonEncode({'user': s.user.toJson(), 'store': s.store!.toJson()}),
    );
  } catch (_) {}
}

Future<AuthSession?> loadOfflineSession({required String refreshToken}) async {
  try {
    final raw = (await SharedPreferences.getInstance()).getString(_sessionKey);
    if (raw == null) return null;
    final j = jsonDecode(raw) as Map<String, dynamic>;
    return AuthSession(
      accessToken: '',
      refreshToken: refreshToken,
      user: UserInfo.fromJson(j['user'] as Map<String, dynamic>),
      store: StoreInfo.fromJson(j['store'] as Map<String, dynamic>),
      requiresStoreSelection: false,
    );
  } catch (_) {
    return null;
  }
}

Future<void> clearOfflineSession() async {
  try {
    await (await SharedPreferences.getInstance()).remove(_sessionKey);
  } catch (_) {}
}

final clockProvider = Provider<DateTime Function()>((_) => DateTime.now);

/// true = đang ở chế độ offline (BR-68). Có mạng lại thì tự về online.
class OfflineController extends Notifier<bool> {
  Timer? _timer;

  @override
  bool build() {
    ref.onDispose(() => _timer?.cancel());
    return false;
  }

  void setOffline(bool v) {
    if (v == state) return;
    state = v;
    _timer?.cancel();
    _timer = v
        ? Timer.periodic(const Duration(seconds: 10), (_) => probe())
        : null;
  }

  /// Gọi thử máy chủ; có phản hồi (kể cả 4xx) nghĩa là đã có mạng.
  Future<bool> probe() async {
    try {
      await ref
          .read(apiProvider)
          .get<dynamic>('/api/me')
          .timeout(const Duration(seconds: 3));
    } catch (e) {
      if (e is DioException && CancelToken.isCancel(e)) return false;
      if (e is TimeoutException || isOfflineFailure(ApiException.from(e))) {
        setOffline(true);
        return false;
      }
    }
    setOffline(false);
    return true;
  }
}

final offlineProvider = NotifierProvider<OfflineController, bool>(
  OfflineController.new,
);
