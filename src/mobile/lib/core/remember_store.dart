import 'package:flutter_secure_storage/flutter_secure_storage.dart';

class RememberedLogin {
  const RememberedLogin(this.username, this.password);
  final String username, password;
}

/// Ghi nhớ tài khoản ở màn đăng nhập; tách khỏi TokenStore vì đăng xuất không xóa.
abstract class RememberStore {
  Future<RememberedLogin?> read();
  Future<void> save(String username, String password);
  Future<void> clear();
  Future<void> clearPassword();
  Future<bool> isOn();
  Future<void> updatePassword(String password);
}

class SecureRememberStore implements RememberStore {
  SecureRememberStore([FlutterSecureStorage? storage])
    : _s = storage ?? const FlutterSecureStorage();
  final FlutterSecureStorage _s;

  static const _kUser = 'remember_username';
  static const _kPass = 'remember_password';
  static const _kOn = 'remember_on';

  @override
  Future<bool> isOn() async => await _s.read(key: _kOn) == '1';

  @override
  Future<RememberedLogin?> read() async {
    if (!await isOn()) return null;
    final u = await _s.read(key: _kUser);
    if (u == null || u.isEmpty) return null;
    return RememberedLogin(u, await _s.read(key: _kPass) ?? '');
  }

  @override
  Future<void> save(String username, String password) async {
    await _s.write(key: _kOn, value: '1');
    await _s.write(key: _kUser, value: username);
    await _s.write(key: _kPass, value: password);
  }

  @override
  Future<void> clear() async {
    await _s.delete(key: _kOn);
    await _s.delete(key: _kUser);
    await _s.delete(key: _kPass);
  }

  @override
  Future<void> clearPassword() => _s.delete(key: _kPass);

  @override
  Future<void> updatePassword(String password) async {
    if (await isOn()) await _s.write(key: _kPass, value: password);
  }
}
