import 'dart:async';
import 'dart:io';
import 'dart:math';

import 'package:flutter/foundation.dart';
import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';
import 'package:shared_preferences/shared_preferences.dart';

import '../../core/api_client.dart';
import '../../core/auth.dart';
import '../../core/models.dart';
import '../../core/theme.dart';
import '../auth/error_box.dart';
import '../cart/cart_provider.dart';
import '../offline/catalog_controller.dart';
import '../scan/result_sheet.dart';
import '../scan/scan_logic.dart';
import 'photo_source.dart';
import 'product_api.dart';
import 'product_image.dart';

/// Thư mục tạm của app (cache/ trên Android); test có thể đổi.
@visibleForTesting
Directory photoTempRoot = Directory.systemTemp;

/// A12: tạo/sửa sản phẩm. Tạo từ barcode bao bì khi `barcode` được điền sẵn.
class ProductFormScreen extends ConsumerStatefulWidget {
  const ProductFormScreen({
    super.key,
    this.product,
    this.barcode,
    this.canAddToCart = false,
  });
  final Product? product;
  final String? barcode;
  final bool canAddToCart;

  @override
  ConsumerState<ProductFormScreen> createState() => _ProductFormScreenState();
}

class _ProductFormScreenState extends ConsumerState<ProductFormScreen> {
  late final _name = TextEditingController(text: widget.product?.name);
  late final _price = TextEditingController(
    text: widget.product?.salePrice.round().toString(),
  );
  late final _cost = TextEditingController(
    text: widget.product?.costPrice?.round().toString(),
  );
  late final _stock = TextEditingController(
    text: widget.product == null ? '0' : '',
  );
  late final _barcode = TextEditingController(
    text: widget.product?.barcode ?? widget.barcode,
  );
  IdName? _category, _unit;
  late bool _track = widget.product?.trackStock ?? false;
  // Ngày thuần yyyy-MM-dd; null = không có hạn.
  late String? _expiry = widget.product?.expiryDate;
  bool _busy = false;
  String? _error;
  Map<String, String> _errors = {};
  SaveResult? _saved;
  String? _thumbUrl;
  bool _submitted = false;

  // BR-05b: giữ nguyên khi "Thử lại" để server không tạo trùng.
  final String _requestId = _newUuid();
  bool _netError = false;
  Uint8List? _photo;
  bool _removePhoto = false, _permDenied = false;
  String? _photoPath;
  bool _photoBusy = false, _photoFailed = false;

  bool get _edit => widget.product != null;
  bool get _quick => !_edit && widget.barcode != null;

  static String _newUuid() {
    final r = Random.secure();
    final b = List<int>.generate(16, (_) => r.nextInt(256));
    b[6] = (b[6] & 0x0f) | 0x40;
    b[8] = (b[8] & 0x3f) | 0x80;
    final h = b.map((x) => x.toRadixString(16).padLeft(2, '0')).join();
    return '${h.substring(0, 8)}-${h.substring(8, 12)}-${h.substring(12, 16)}-'
        '${h.substring(16, 20)}-${h.substring(20)}';
  }

  String get _prefKey => 'last_${ref.read(authProvider).session?.user.id ?? 0}';

  @override
  void initState() {
    super.initState();
    final p = widget.product;
    if (p != null) {
      _category = IdName(id: p.categoryId, name: p.categoryName);
      _unit = IdName(id: p.unitId, name: p.unitName);
    } else if (_quick) {
      _loadLast();
    }
  }

  // Danh mục/đơn vị của SP tạo gần nhất trên máy này, lưu dạng "id|tên".
  Future<void> _loadLast() async {
    final prefs = await SharedPreferences.getInstance();
    IdName? read(String k) {
      final v = prefs.getString('${_prefKey}_$k')?.split('|');
      final id = v == null ? null : int.tryParse(v.first);
      return id == null ? null : IdName(id: id, name: v!.skip(1).join('|'));
    }

    if (!mounted) return;
    setState(() {
      _category ??= read('category');
      _unit ??= read('unit');
    });
  }

  Future<void> _rememberLast() async {
    final prefs = await SharedPreferences.getInstance();
    await prefs.setString(
      '${_prefKey}_category',
      '${_category!.id}|${_category!.name}',
    );
    await prefs.setString('${_prefKey}_unit', '${_unit!.id}|${_unit!.name}');
  }

  @override
  void dispose() {
    for (final c in [_name, _price, _cost, _stock, _barcode]) {
      c.dispose();
    }
    _deleteFile(_photoPath);
    super.dispose();
  }

  Future<void> _pick(
    String title,
    List<IdName> items,
    IdName? current,
    String key,
  ) async {
    final r = await showModalBottomSheet<IdName>(
      context: context,
      isScrollControlled: true,
      showDragHandle: true,
      builder: (_) => _PickerSheet(title: title, items: items, keyPrefix: key),
    );
    if (r != null) {
      setState(() {
        if (key == 'category') {
          _category = r;
        } else {
          _unit = r;
        }
      });
      _clearFixed();
    }
  }

  Future<void> _pickExpiry() async {
    final cur = DateTime.tryParse(_expiry ?? '');
    final first = DateTime(2000);
    final last = DateTime(2099, 12, 31);
    var init = cur ?? DateUtils.dateOnly(DateTime.now());
    if (init.isBefore(first)) init = first;
    if (init.isAfter(last)) init = last;
    final d = await showDatePicker(
      context: context,
      locale: const Locale('vi'),
      initialDate: init,
      firstDate: first,
      lastDate: last,
    );
    if (d == null || !mounted) return;
    String two(int n) => n.toString().padLeft(2, '0');
    setState(() {
      _expiry = '${d.year.toString().padLeft(4, '0')}-${two(d.month)}-${two(d.day)}';
      _errors = {..._errors}..remove('expiryDate');
    });
  }

  Widget _expiryField() => InkWell(
    key: const Key('f_expiry'),
    onTap: _pickExpiry,
    child: InputDecorator(
      decoration: InputDecoration(
        labelText: 'Hạn sử dụng',
        hintText: 'Không có hạn',
        errorText: _errors['expiryDate'],
        suffixIcon: _expiry == null
            ? const Icon(Icons.calendar_today_outlined)
            : IconButton(
                key: const Key('f_expiry_clear'),
                tooltip: 'Xóa hạn',
                icon: const Icon(Icons.close),
                onPressed: () => setState(() => _expiry = null),
              ),
      ),
      isEmpty: _expiry == null,
      child: _expiry == null ? null : Text(formatExpiry(_expiry) ?? _expiry!),
    ),
  );

  Future<void> _scanBarcode() async {
    final code = await context.push<String>('/scan-pick');
    if (code == null || !mounted) return;
    if (!isValidBarcode(code)) {
      setState(
        () => _errors = {..._errors, 'barcode': 'Mã không hợp lệ làm barcode'},
      );
      return;
    }
    final found = await ref.read(productApiProvider).lookup(code);
    if (!mounted) return;
    if (found.kind == LookupKind.found &&
        found.product!.id != widget.product?.id) {
      setState(
        () => _errors = {
          ..._errors,
          'barcode': 'Mã vạch đã được dùng cho sản phẩm ${found.product!.name}',
        },
      );
      return;
    }
    setState(() {
      _barcode.text = code;
      _errors = {..._errors}..remove('barcode');
    });
  }

  // Sau lần Lưu đầu, lỗi bắt buộc tự mất khi ô đã hợp lệ.
  void _clearFixed() {
    if (!_submitted) return;
    final e = {..._errors};
    if (_name.text.trim().isNotEmpty) e.remove('name');
    if (_category != null) e.remove('categoryId');
    if (_unit != null) e.remove('unitId');
    if (_price.text.isNotEmpty) e.remove('salePrice');
    setState(() => _errors = e);
  }

  bool _validate() {
    final e = <String, String>{};
    if (_name.text.trim().isEmpty) e['name'] = 'Vui lòng nhập tên sản phẩm.';
    if (_category == null) e['categoryId'] = 'Vui lòng chọn danh mục.';
    if (_unit == null) e['unitId'] = 'Vui lòng chọn đơn vị tính.';
    if (_price.text.isEmpty) e['salePrice'] = 'Vui lòng nhập giá bán.';
    final b = _barcode.text.trim();
    if (b.isNotEmpty && !isValidBarcode(b)) {
      e['barcode'] = 'Mã không hợp lệ làm barcode';
    }
    setState(() => _errors = e);
    return e.isEmpty;
  }

  Future<void> _save() async {
    _submitted = true;
    if (!_validate()) return;
    final isAdmin = ref.read(isAdminProvider);
    final showStock = !_edit || (!widget.product!.trackStock && _track);
    final body = <String, dynamic>{
      'name': _name.text.trim(),
      'categoryId': _category!.id,
      'unitId': _unit!.id,
      'salePrice': int.parse(_price.text),
      'barcode': _barcode.text.trim().isEmpty ? null : _barcode.text.trim(),
      'trackStock': _track,
      if (showStock && _track) 'stockQty': int.tryParse(_stock.text) ?? 0,
      if (isAdmin)
        'costPrice': _cost.text.isEmpty ? null : int.parse(_cost.text),
      // PUT không gửi khóa thì server giữ nguyên, nên luôn gửi giá trị hiện tại.
      'expiryDate': _expiry,
      if (_edit)
        'version': widget.product!.version
      else
        'clientRequestId': _requestId,
    };
    if (!_edit && !await _confirmNoDuplicate()) return;
    if (!mounted) return;
    await _post(body);
  }

  static const _from =
      'àáảãạăằắẳẵặâầấẩẫậèéẻẽẹêềếểễệìíỉĩịòóỏõọôồốổỗộơờớởỡợùúủũụưừứửữựỳýỷỹỵđ';
  static const _to =
      'aaaaaaaaaaaaaaaaaeeeeeeeeeeeiiiiiooooooooooooooooouuuuuuuuuuuyyyyyd';
  static String _fold(String v) => v.trim().toLowerCase().split('').map((c) {
    final i = _from.indexOf(c);
    return i < 0 ? c : _to[i];
  }).join();

  // Trả về false nếu người dùng hủy hoặc đã chuyển sang gắn mã vào SP có sẵn.
  Future<bool> _confirmNoDuplicate() async {
    Product? dup;
    setState(() {
      _busy = true;
      _error = null;
    });
    try {
      final page = await ref
          .read(productApiProvider)
          .list(search: _name.text.trim());
      for (final p in page.items) {
        if (_fold(p.name) == _fold(_name.text) && p.unitId == _unit!.id) {
          dup = p;
          break;
        }
      }
    } on ApiException {
      return true;
    } finally {
      if (mounted) setState(() => _busy = false);
    }
    if (dup == null || !mounted) return true;
    final d = dup;
    final bc = _barcode.text.trim();
    final canAttach = bc.isNotEmpty && (d.barcode ?? '').isEmpty;
    final choice = await showDialog<String>(
      context: context,
      builder: (ctx) => AlertDialog(
        key: const Key('dup_dialog'),
        title: Text('Đã có sản phẩm ${d.name} (${d.code})'),
        content: Text(
          'Giá ${formatVnd(d.salePrice)} · '
          '${(d.barcode ?? '').isEmpty ? 'chưa có mã vạch' : 'mã vạch ${d.barcode}'}',
          key: const Key('dup_info'),
        ),
        actions: [
          if (canAttach)
            TextButton(
              key: const Key('dup_attach'),
              onPressed: () => Navigator.pop(ctx, 'attach'),
              child: const Text('Gắn mã này vào sản phẩm đó'),
            ),
          TextButton(
            key: const Key('dup_create'),
            onPressed: () => Navigator.pop(ctx, 'create'),
            child: const Text('Vẫn tạo mới'),
          ),
          TextButton(
            key: const Key('dup_cancel'),
            onPressed: () => Navigator.pop(ctx),
            child: const Text('Hủy'),
          ),
        ],
      ),
    );
    if (choice == 'create') return true;
    if (choice == 'attach' && mounted) await _attachTo(d, bc);
    return false;
  }

  Future<void> _attachTo(Product dup, String bc) async {
    setState(() => _busy = true);
    try {
      final p = await ref.read(productApiProvider).attachBarcode(dup.id, bc);
      if (!mounted) return;
      setState(() => _busy = false);
      await showModalBottomSheet<void>(
        context: context,
        isScrollControlled: true,
        showDragHandle: true,
        builder: (ctx) => ResultSheet(
          result: LookupResult(LookupKind.found, product: p),
          priceOnly: !widget.canAddToCart,
          canCreate: false,
          onAdd: (q) {
            ref.read(cartProvider.notifier).add(p, q);
            Navigator.pop(ctx);
          },
        ),
      );
      if (mounted) context.pop(true);
    } on ApiException catch (e) {
      if (mounted) setState(() => _error = friendlyError(e));
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  Future<void> _pickPhoto(bool camera) async {
    final src = ref.read(photoSourceProvider);
    try {
      final b = await src.pick(camera: camera);
      if (b == null || !mounted) return;
      if (b.path != _photoPath) _deleteFile(_photoPath);
      setState(() {
        _photo = b.bytes;
        _photoPath = b.path;
        _removePhoto = false;
        _permDenied = false;
      });
    } on PhotoPermissionDenied {
      if (mounted) setState(() => _permDenied = true);
    } on FormatException {
      if (mounted) setState(() => _error = 'Không đọc được ảnh này.');
    }
  }

  // Sản phẩm đã lưu; lỗi ảnh không tạo thêm sản phẩm, chỉ gửi lại PUT/DELETE ảnh.
  Future<void> _syncPhoto(int id, String code) async {
    final photo = _photo;
    if (photo == null && !_removePhoto) return;
    final api = ref.read(productApiProvider);
    final cart = ref.read(cartProvider.notifier);
    if (mounted) {
      setState(() {
        _photoBusy = true;
        _photoFailed = false;
      });
    }
    try {
      if (photo != null) {
        if (kDebugMode && _debugUploadDelayMs > 0) {
          await Future<void>.delayed(
            Duration(milliseconds: _debugUploadDelayMs),
          );
        }
        await api.uploadImage(id, photo);
        _deleteFile(_photoPath);
        _photoPath = null;
        // Dòng giỏ có thể đã được thêm trước khi ảnh tải xong: cập nhật lại thumbnail.
        final thumb = (await api.lookup(code)).product?.thumbUrl;
        if (thumb != null) {
          _thumbUrl = thumb;
          cart.setThumb(id, thumb);
        }
      } else {
        await api.deleteImage(id);
      }
      if (mounted) setState(() => _photoBusy = false);
    } on ApiException {
      if (mounted) {
        setState(() {
          _photoBusy = false;
          _photoFailed = true;
        });
      }
    }
  }

  static const _debugUploadDelayMs = int.fromEnvironment(
    'DEBUG_IMAGE_UPLOAD_DELAY_MS',
  );

  // Chỉ xóa tệp do chính form này chọn/chụp, theo đúng XFile.path; nếu tệp nằm trong
  // thư mục con trực tiếp của cache/ (image_picker tạo cho ảnh thư viện) thì xóa luôn thư mục đó.
  static void _deleteFile(String? path) {
    if (path == null) return;
    try {
      final f = File(path);
      if (f.existsSync()) f.deleteSync();
      final dir = f.parent;
      if (dir.parent.absolute.path == photoTempRoot.absolute.path &&
          dir.existsSync()) {
        dir.deleteSync(recursive: true);
      }
    } catch (_) {}
  }

  Widget _imageSection() {
    final cs = Theme.of(context).colorScheme;
    final existing = _edit && !_removePhoto ? widget.product!.imageUrl : null;
    final has = _photo != null || existing != null;
    return Column(
      key: const Key('img_section'),
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Text('Ảnh sản phẩm', style: Theme.of(context).textTheme.titleSmall),
        const SizedBox(height: AppSpacing.sm),
        Row(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            _photo != null
                ? ClipRRect(
                    borderRadius: BorderRadius.circular(8),
                    child: Image.memory(
                      _photo!,
                      key: const Key('img_preview'),
                      width: 120,
                      height: 120,
                      fit: BoxFit.cover,
                    ),
                  )
                : ProductImage(
                    url: existing,
                    size: 160,
                    productId: widget.product?.id,
                    unavailable:
                        _edit &&
                        !_removePhoto &&
                        widget.product!.imageUnavailable,
                  ),
            const SizedBox(width: AppSpacing.md),
            Expanded(
              child: Wrap(
                spacing: AppSpacing.sm,
                children: [
                  OutlinedButton.icon(
                    key: const Key('img_camera'),
                    onPressed: () => _pickPhoto(true),
                    icon: const Icon(Icons.photo_camera_outlined),
                    label: Text(has ? 'Chụp lại' : 'Chụp ảnh'),
                  ),
                  OutlinedButton.icon(
                    key: const Key('img_gallery'),
                    onPressed: () => _pickPhoto(false),
                    icon: const Icon(Icons.photo_library_outlined),
                    label: const Text('Chọn ảnh'),
                  ),
                  if (has)
                    TextButton(
                      key: const Key('img_remove'),
                      onPressed: () => setState(() {
                        _deleteFile(_photoPath);
                        _photoPath = null;
                        _photo = null;
                        _removePhoto = _edit;
                      }),
                      child: const Text('Xóa ảnh'),
                    ),
                ],
              ),
            ),
          ],
        ),
        if (_permDenied)
          Container(
            key: const Key('img_perm_help'),
            margin: const EdgeInsets.only(top: AppSpacing.sm),
            padding: const EdgeInsets.all(AppSpacing.md),
            decoration: BoxDecoration(
              color: cs.surfaceContainerHighest,
              borderRadius: BorderRadius.circular(8),
            ),
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                const Text(
                  'Chưa có quyền dùng camera. Bạn vẫn có thể lưu sản phẩm không ảnh, hoặc cấp quyền trong Cài đặt.',
                ),
                TextButton(
                  key: const Key('img_open_settings'),
                  onPressed: ref.read(photoSourceProvider).openSettings,
                  child: const Text('Mở cài đặt'),
                ),
              ],
            ),
          ),
      ],
    );
  }

  Future<void> _post(Map<String, dynamic> body) async {
    setState(() {
      _busy = true;
      _error = null;
      _netError = false;
    });
    try {
      final r = await ref
          .read(productApiProvider)
          .save(body, id: widget.product?.id);
      if (!_edit) await _rememberLast();
      unawaited(ref.read(catalogProvider.notifier).syncAfterEdit());
      if (mounted) setState(() => _saved = r);
      unawaited(_syncPhoto(r.product.id, r.product.code));
    } on ApiException catch (e) {
      if (!mounted) return;
      setState(() {
        _netError = friendlyError(e) == networkMessage;
        if (e.code == 'BARCODE_DUPLICATED') {
          _errors = {'barcode': e.message};
        } else if (e.errors.isNotEmpty) {
          _errors = e.errors;
        } else {
          _error = friendlyError(e);
        }
      });
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    final saved = _saved;
    if (saved != null) return _success(saved);
    final isAdmin = ref.watch(isAdminProvider);
    final cats = ref.watch(categoriesProvider);
    final units = ref.watch(unitsProvider);
    final showStock = !_edit || (!widget.product!.trackStock && _track);
    final digits = [FilteringTextInputFormatter.digitsOnly];

    Widget gap() => const SizedBox(height: AppSpacing.lg);
    Widget picker(
      String key,
      String label,
      String hint,
      IdName? v,
      AsyncValue<List<IdName>> list,
      String errKey,
    ) => InkWell(
      key: Key('pick_$key'),
      onTap: () => list.hasValue
          ? _pick(label, list.value!, v, key)
          : ref.invalidate(
              key == 'category' ? categoriesProvider : unitsProvider,
            ),
      child: InputDecorator(
        decoration: InputDecoration(
          labelText: '$label *',
          hintText: hint,
          errorText: _errors[errKey],
          suffixIcon: const Icon(Icons.arrow_drop_down),
        ),
        isEmpty: v == null && list.hasValue,
        child: v != null
            ? Text(v.name)
            : (list.hasValue
                  ? null
                  : Text(
                      list.isLoading
                          ? 'Đang tải...'
                          : '$networkMessage - chạm để thử lại',
                    )),
      ),
    );

    final costW = <Widget>[
      if (isAdmin) ...[
        gap(),
        TextField(
          key: const Key('f_cost'),
          controller: _cost,
          keyboardType: TextInputType.number,
          inputFormatters: digits,
          decoration: InputDecoration(
            labelText: 'Giá nhập (đ)',
            errorText: _errors['costPrice'],
          ),
        ),
      ],
    ];
    final trackW = <Widget>[
      SwitchListTile(
        key: const Key('f_track'),
        contentPadding: EdgeInsets.zero,
        title: const Text('Theo dõi tồn kho'),
        value: _track,
        onChanged: (v) => setState(() => _track = v),
      ),
      if (showStock && _track) ...[
        TextField(
          key: const Key('f_stock'),
          controller: _stock,
          keyboardType: TextInputType.number,
          inputFormatters: digits,
          decoration: InputDecoration(
            labelText: _edit ? 'Tồn khi bật lại theo dõi' : 'Tồn ban đầu',
            errorText: _errors['stockQty'],
          ),
        ),
        gap(),
      ] else if (_edit)
        Padding(
          padding: const EdgeInsets.only(bottom: AppSpacing.lg),
          child: Text('Tồn hiện tại: ${widget.product!.stockQty}'),
        ),
      _expiryField(),
      gap(),
    ];
    return Scaffold(
      appBar: AppBar(title: Text(_edit ? 'Sửa sản phẩm' : 'Thêm sản phẩm')),
      body: SafeArea(
        child: SingleChildScrollView(
          padding: const EdgeInsets.all(AppSpacing.lg),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.stretch,
            children: [
              if (_edit)
                Padding(
                  padding: const EdgeInsets.only(bottom: AppSpacing.lg),
                  child: Text('Mã ${widget.product!.code}'),
                ),
              TextField(
                key: const Key('f_name'),
                autofocus: _quick,
                controller: _name,
                onChanged: (_) => _clearFixed(),
                decoration: InputDecoration(
                  labelText: 'Tên sản phẩm *',
                  hintText: 'VD: Mì Hảo Hảo tôm chua cay 75g',
                  errorText: _errors['name'],
                ),
              ),
              gap(),
              picker(
                'category',
                'Danh mục',
                'Chọn danh mục',
                _category,
                cats,
                'categoryId',
              ),
              gap(),
              picker(
                'unit',
                'Đơn vị tính',
                'Chọn đơn vị tính',
                _unit,
                units,
                'unitId',
              ),
              gap(),
              TextField(
                key: const Key('f_price'),
                controller: _price,
                onChanged: (_) => _clearFixed(),
                keyboardType: TextInputType.number,
                inputFormatters: digits,
                decoration: InputDecoration(
                  labelText: 'Giá bán (đ) *',
                  hintText: 'VD: 5.000',
                  errorText: _errors['salePrice'],
                ),
              ),
              if (!_quick) ...costW,
              gap(),
              TextField(
                key: const Key('f_barcode'),
                controller: _barcode,
                readOnly: widget.barcode != null,
                onChanged: (_) {
                  if (_errors.containsKey('barcode')) {
                    setState(() => _errors = {..._errors}..remove('barcode'));
                  }
                },
                decoration: InputDecoration(
                  labelText: 'Barcode',
                  errorText: _errors['barcode'],
                  suffixIcon: TextButton(
                    key: const Key('scan_barcode'),
                    onPressed: _scanBarcode,
                    child: Text(
                      _barcode.text.isEmpty ? 'Quét barcode' : 'Quét lại',
                    ),
                  ),
                ),
              ),
              if (!_quick)
                ...trackW
              else
                ExpansionTile(
                  key: const Key('more_toggle'),
                  tilePadding: EdgeInsets.zero,
                  shape: const Border(),
                  collapsedShape: const Border(),
                  title: const Text('Thêm chi tiết'),
                  children: [
                    ...costW,
                    gap(),
                    ...trackW,
                    _imageSection(),
                    gap(),
                  ],
                ),
              if (!_quick) ...[gap(), _imageSection()],
              gap(),
              if (_error != null)
                ErrorBox(key: const Key('form_error'), message: _error!),
              FilledButton(
                key: const Key('f_save'),
                style: FilledButton.styleFrom(
                  minimumSize: const Size.fromHeight(56),
                ),
                onPressed: _busy ? null : _save,
                child: _busy
                    ? const SizedBox(
                        width: 24,
                        height: 24,
                        child: CircularProgressIndicator(strokeWidth: 2),
                      )
                    : Text(_netError ? 'Thử lại' : 'Lưu'),
              ),
            ],
          ),
        ),
      ),
    );
  }

  Widget _success(SaveResult r) {
    final sem = Theme.of(context).extension<AppSemanticColors>()!;
    return Scaffold(
      appBar: AppBar(
        automaticallyImplyLeading: false,
        title: const Text('Đã lưu'),
      ),
      body: SafeArea(
        child: Padding(
          padding: const EdgeInsets.all(AppSpacing.lg),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.stretch,
            children: [
              Icon(Icons.check_circle, size: 64, color: sem.success),
              const SizedBox(height: AppSpacing.md),
              Text(
                r.product.name,
                textAlign: TextAlign.center,
                style: Theme.of(context).textTheme.titleLarge,
              ),
              Text(
                'Mã ${r.product.code}',
                key: const Key('saved_code'),
                textAlign: TextAlign.center,
              ),
              if (r.product.approvalStatus == 'Pending' ||
                  (r.product.approvalStatus == 'Approved' &&
                      ref.read(isAdminProvider)))
                Padding(
                  padding: const EdgeInsets.only(top: AppSpacing.md),
                  child: Text(
                    r.product.approvalStatus == 'Pending'
                        ? 'Đã gửi chủ cửa hàng duyệt'
                        : 'Đã duyệt',
                    key: const Key('saved_approval'),
                    textAlign: TextAlign.center,
                  ),
                ),
              for (final w in r.warnings)
                Container(
                  margin: const EdgeInsets.only(top: AppSpacing.md),
                  padding: const EdgeInsets.all(AppSpacing.md),
                  decoration: BoxDecoration(
                    color: sem.warningBg,
                    borderRadius: BorderRadius.circular(8),
                  ),
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      Text(w.message, style: TextStyle(color: sem.warning)),
                    ],
                  ),
                ),
              if (_photoBusy)
                const Padding(
                  key: Key('img_uploading'),
                  padding: EdgeInsets.only(top: AppSpacing.md),
                  child: Row(
                    mainAxisAlignment: MainAxisAlignment.center,
                    children: [
                      SizedBox(
                        width: 20,
                        height: 20,
                        child: CircularProgressIndicator(strokeWidth: 2),
                      ),
                      SizedBox(width: AppSpacing.sm),
                      Text('Đang tải ảnh'),
                    ],
                  ),
                ),
              if (_photoFailed)
                Padding(
                  key: const Key('img_upload_error'),
                  padding: const EdgeInsets.only(top: AppSpacing.md),
                  child: Row(
                    mainAxisAlignment: MainAxisAlignment.center,
                    children: [
                      const Text('Chưa tải được ảnh'),
                      TextButton(
                        key: const Key('img_retry'),
                        onPressed: _photoBusy
                            ? null
                            : () => _syncPhoto(r.product.id, r.product.code),
                        child: const Text('Thử lại'),
                      ),
                    ],
                  ),
                ),
              const Spacer(),
              if (widget.canAddToCart) ...[
                FilledButton(
                  key: const Key('saved_add_cart'),
                  style: FilledButton.styleFrom(
                    minimumSize: const Size.fromHeight(56),
                  ),
                  onPressed: () {
                    final cart = ref.read(cartProvider.notifier);
                    cart.add(r.product, 1);
                    if (_thumbUrl != null) {
                      cart.setThumb(r.product.id, _thumbUrl!);
                    }
                    context.go('/sell');
                  },
                  child: const Text('Thêm vào giỏ ngay'),
                ),
                const SizedBox(height: AppSpacing.sm),
                OutlinedButton(
                  key: const Key('saved_scan_next'),
                  onPressed: () => context.go('/sell'),
                  child: const Text('Quét tiếp'),
                ),
              ] else
                FilledButton(
                  key: const Key('saved_scan_next'),
                  style: FilledButton.styleFrom(
                    minimumSize: const Size.fromHeight(56),
                  ),
                  onPressed: () => context.go('/sell'),
                  child: const Text('Quét tiếp'),
                ),
              const SizedBox(height: AppSpacing.sm),
              OutlinedButton(
                key: const Key('saved_done'),
                onPressed: () => context.pop(true),
                child: const Text('Xong'),
              ),
            ],
          ),
        ),
      ),
    );
  }
}

class _PickerSheet extends StatefulWidget {
  const _PickerSheet({
    required this.title,
    required this.items,
    required this.keyPrefix,
  });
  final String title, keyPrefix;
  final List<IdName> items;

  @override
  State<_PickerSheet> createState() => _PickerSheetState();
}

class _PickerSheetState extends State<_PickerSheet> {
  String _q = '';

  @override
  Widget build(BuildContext context) {
    final shown = widget.items
        .where((i) => i.name.toLowerCase().contains(_q.toLowerCase()))
        .toList();
    return Padding(
      padding: EdgeInsets.only(
        bottom: MediaQuery.of(context).viewInsets.bottom,
      ),
      child: SizedBox(
        height: MediaQuery.of(context).size.height * 0.6,
        child: Column(
          children: [
            Padding(
              padding: const EdgeInsets.all(AppSpacing.lg),
              child: TextField(
                key: Key('${widget.keyPrefix}_search'),
                decoration: InputDecoration(
                  hintText: 'Tìm ${widget.title.toLowerCase()}',
                  prefixIcon: const Icon(Icons.search),
                ),
                onChanged: (v) => setState(() => _q = v),
              ),
            ),
            Expanded(
              child: ListView(
                children: [
                  for (final i in shown)
                    ListTile(
                      key: Key('${widget.keyPrefix}_${i.id}'),
                      title: Text(i.name),
                      onTap: () => Navigator.pop(context, i),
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
