import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';

import '../../core/api_client.dart';
import '../../core/auth.dart';
import '../../core/theme.dart';
import 'error_box.dart';

class ChangePasswordScreen extends ConsumerStatefulWidget {
  const ChangePasswordScreen({super.key});

  @override
  ConsumerState<ChangePasswordScreen> createState() =>
      _ChangePasswordScreenState();
}

class _ChangePasswordScreenState extends ConsumerState<ChangePasswordScreen> {
  final _cur = TextEditingController();
  final _new = TextEditingController();
  final _conf = TextEditingController();
  bool _busy = false;
  String? _error;
  Map<String, String> _fieldErrors = {};

  @override
  void dispose() {
    _cur.dispose();
    _new.dispose();
    _conf.dispose();
    super.dispose();
  }

  Future<void> _submit() async {
    final errs = <String, String>{};
    if (_cur.text.isEmpty) {
      errs['currentPassword'] = 'Vui lòng nhập mật khẩu hiện tại.';
    }
    if (!RegExp(r'^(?=.*[A-Za-z])(?=.*\d).{8,}$').hasMatch(_new.text)) {
      errs['newPassword'] = 'Mật khẩu tối thiểu 8 ký tự, có chữ và số.';
    }
    if (_conf.text != _new.text) {
      errs['confirmPassword'] = 'Mật khẩu xác nhận không khớp.';
    }
    if (errs.isNotEmpty) {
      setState(() {
        _fieldErrors = errs;
        _error = null;
      });
      return;
    }
    setState(() {
      _busy = true;
      _error = null;
      _fieldErrors = {};
    });
    try {
      final forced =
          ref.read(authProvider).session?.user.mustChangePassword ?? false;
      final router = GoRouter.of(context);
      await ref
          .read(authProvider.notifier)
          .changePassword(_cur.text, _new.text, _conf.text);
      router.go(forced ? '/products' : '/account');
    } on ApiException catch (e) {
      if (mounted) {
        setState(() {
          _fieldErrors = e.errors;
          _error = e.errors.isEmpty ? e.message : null;
        });
      }
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    final forced = ref.watch(
      authProvider.select((s) => s.session?.user.mustChangePassword ?? false),
    );
    Widget field(
      String key,
      String label,
      TextEditingController c,
      String errKey,
    ) => Padding(
      padding: const EdgeInsets.only(bottom: AppSpacing.lg),
      child: TextField(
        key: Key(key),
        controller: c,
        obscureText: true,
        decoration: InputDecoration(
          labelText: label,
          hintText: label.startsWith('Nhập')
              ? label
              : 'Nhập ${label.toLowerCase()}',
          errorText: _fieldErrors[errKey],
        ),
      ),
    );

    return PopScope(
      canPop: !forced,
      child: Scaffold(
        appBar: AppBar(
          automaticallyImplyLeading: !forced,
          title: Text(forced ? 'Đặt mật khẩu mới' : 'Đổi mật khẩu'),
        ),
        body: SafeArea(
          child: ListView(
            padding: const EdgeInsets.all(AppSpacing.lg),
            children: [
              if (forced)
                const Padding(
                  padding: EdgeInsets.only(bottom: AppSpacing.lg),
                  child: Text(
                    'Bạn cần đặt mật khẩu mới trước khi sử dụng ứng dụng.',
                  ),
                ),
              field('pw_current', 'Mật khẩu hiện tại', _cur, 'currentPassword'),
              field('pw_new', 'Mật khẩu mới', _new, 'newPassword'),
              field(
                'pw_confirm',
                'Nhập lại mật khẩu mới',
                _conf,
                'confirmPassword',
              ),
              Padding(
                padding: const EdgeInsets.only(bottom: AppSpacing.lg),
                child: Text(
                  'Tối thiểu 8 ký tự, gồm cả chữ và số.',
                  style: Theme.of(context).textTheme.bodySmall,
                ),
              ),
              if (_error != null)
                ErrorBox(key: const Key('pw_error'), message: _error!),
              FilledButton(
                key: const Key('pw_submit'),
                style: FilledButton.styleFrom(
                  minimumSize: const Size.fromHeight(56),
                ),
                onPressed: _busy ? null : _submit,
                child: _busy
                    ? const SizedBox(
                        width: 24,
                        height: 24,
                        child: CircularProgressIndicator(strokeWidth: 2),
                      )
                    : const Text('Lưu mật khẩu'),
              ),
            ],
          ),
        ),
      ),
    );
  }
}
