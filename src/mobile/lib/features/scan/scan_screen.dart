import 'dart:async';

import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';
import 'package:image_picker/image_picker.dart';
import 'package:mobile_scanner/mobile_scanner.dart';

import '../../core/api_client.dart';
import '../../core/auth.dart';
import '../../core/models.dart';
import '../../core/theme.dart';
import '../cart/cart_provider.dart';
import '../offline/catalog_controller.dart';
import '../offline/offline_lookup.dart' show OfflineAge;
import '../offline/offline_state.dart';
import '../offline/offline_widgets.dart';
import '../products/approval_badge.dart';
import '../products/attach_sheet.dart';
import '../products/product_api.dart';
import 'result_sheet.dart';
import 'scan_logic.dart';

const _settingsChannel = MethodChannel('grocery/settings');

const _formats = [
  BarcodeFormat.qrCode,
  BarcodeFormat.ean13,
  BarcodeFormat.ean8,
  BarcodeFormat.upcA,
  BarcodeFormat.upcE,
  BarcodeFormat.code128,
];

class _SystemFeedbackDevice implements FeedbackDevice {
  const _SystemFeedbackDevice();

  @override
  Future<void> vibrate(int pulses) async {
    for (var i = 0; i < pulses; i++) {
      if (i > 0) await Future<void>.delayed(const Duration(milliseconds: 150));
      await HapticFeedback.mediumImpact();
    }
  }

  // Không có asset âm thanh riêng: dùng 2 âm hệ thống khác nhau.
  @override
  Future<void> tone(FeedbackKind kind) => SystemSound.play(
    kind == FeedbackKind.success
        ? SystemSoundType.click
        : SystemSoundType.alert,
  );
}

final feedbackDeviceProvider = Provider<FeedbackDevice>(
  (_) => const _SystemFeedbackDevice(),
);

/// A04. `pick`: trả mã quét được cho màn gọi (form sản phẩm).
/// `lookupOnly`: luôn ở chế độ Tra giá (quét từ A11).
class ScanScreen extends ConsumerStatefulWidget {
  const ScanScreen({super.key, this.pick = false, this.lookupOnly = false});
  final bool pick, lookupOnly;

  @override
  ConsumerState<ScanScreen> createState() => _ScanScreenState();
}

class _ScanScreenState extends ConsumerState<ScanScreen> {
  final _gate = ScanGate();
  MobileScannerController? _controller;
  bool _sell = false;
  bool _torch = false;
  Color? _flash;
  Timer? _flashTimer;
  BuildContext? _sheetContext;

  bool get _priceOnly => widget.lookupOnly || !_sell;

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();
    // Tab khác đang hiện thì tắt camera.
    final active = TickerMode.of(context);
    if (active && _controller == null) {
      _controller = MobileScannerController(formats: _formats);
    } else if (!active && _controller != null) {
      _controller!.dispose();
      _controller = null;
      _torch = false;
      // Đổi tab thì đóng thẻ kết quả đang mở.
      final sheet = _sheetContext;
      if (sheet != null) {
        WidgetsBinding.instance.addPostFrameCallback((_) {
          if (sheet.mounted) Navigator.pop(sheet);
        });
      }
    }
  }

  @override
  void dispose() {
    _flashTimer?.cancel();
    _controller?.dispose();
    super.dispose();
  }

  void _feedback(FeedbackKind kind) {
    final s = ref.read(settingsProvider);
    unawaited(
      playScanFeedback(
        ref.read(feedbackDeviceProvider),
        kind,
        haptic: s.haptic,
        sound: s.sound,
      ),
    );
    final theme = Theme.of(context);
    setState(
      () => _flash = kind == FeedbackKind.success
          ? theme.extension<AppSemanticColors>()!.success
          : theme.colorScheme.error,
    );
    _flashTimer?.cancel();
    _flashTimer = Timer(const Duration(milliseconds: 200), () {
      if (mounted) setState(() => _flash = null);
    });
  }

  void _onDetect(BarcodeCapture c) {
    if (_gate.open || ref.read(offlineAgeProvider) == OfflineAge.blocked) {
      return;
    }
    final raw = c.barcodes
        .map((b) => b.rawValue)
        .whereType<String>()
        .firstOrNull;
    if (raw == null) return;
    final code = normalizeCode(raw);
    if (code.isEmpty || !_gate.accept(code, DateTime.now())) return;
    _handle(code);
  }

  Future<void> _handle(String code, {LookupResult? prefetched}) async {
    if (_gate.open) return;
    _gate.open = true;
    try {
      if (widget.pick) {
        if (mounted) {
          _feedback(FeedbackKind.success);
          context.pop(code);
        }
        return;
      }
      var again = true;
      var first = true;
      while (again && mounted) {
        again = false;
        final result = first && prefetched != null
            ? prefetched
            : await ref.read(lookupServiceProvider).lookup(code);
        first = false;
        if (!mounted) return;
        _feedback(feedbackKindFor(result));
        final action = await showModalBottomSheet<ResultAction>(
          context: context,
          isScrollControlled: true,
          showDragHandle: true,
          builder: (ctx) {
            _sheetContext = ctx;
            return ResultSheet(
              result: result,
              priceOnly: _priceOnly,
              canCreate: ref.read(canManageProductsProvider),
              onAdd: result.product == null
                  ? null
                  : (q) {
                      final n = ref.read(cartProvider.notifier);
                      if (result.product!.scaleAmount != null) {
                        n.addScale(result.product!, code);
                      } else {
                        n.add(result.product!, q);
                      }
                      ScaffoldMessenger.of(context).showSnackBar(
                        SnackBar(
                          duration: const Duration(seconds: 1),
                          content: Text('Đã thêm ${result.product!.name}'),
                        ),
                      );
                    },
            );
          },
        );
        _sheetContext = null;
        if (action == ResultAction.retry) again = true;
        if (action == ResultAction.create && mounted) {
          if (!isValidBarcode(code)) {
            ScaffoldMessenger.of(context).showSnackBar(
              const SnackBar(content: Text('Mã không hợp lệ làm barcode')),
            );
          } else {
            // Không await: "Quét tiếp" dùng go('/sell') nên future của push
            // không hoàn tất và cổng quét sẽ kẹt mở.
            unawaited(
              context.push(
                '/products/form',
                extra: {'barcode': code, 'canAddToCart': !_priceOnly},
              ),
            );
          }
        }
        if (action == ResultAction.attach && mounted) {
          final p = await showAttachSheet(context, barcode: code);
          if (p != null && mounted) {
            _snack('Đã gắn mã $code vào ${p.name}');
            prefetched = LookupResult(LookupKind.found, product: p);
            first = true;
            again = true;
          }
        }
      }
    } finally {
      // Đóng thẻ thì đọc tiếp, kể cả cùng mã.
      _gate.release(DateTime.now());
    }
  }

  Future<void> _manual() async {
    final r = await showModalBottomSheet<(String, LookupResult)>(
      context: context,
      isScrollControlled: true,
      showDragHandle: true,
      builder: (_) => const _ManualSheet(),
    );
    if (r != null) _handle(r.$1, prefetched: r.$2);
  }

  void _snack(String msg) =>
      ScaffoldMessenger.of(context).showSnackBar(SnackBar(content: Text(msg)));

  // Chỉ đọc clipboard khi bấm nút.
  Future<void> _paste() async {
    final data = await Clipboard.getData(Clipboard.kTextPlain);
    if (!mounted) return;
    final r = normalizePasted(data?.text);
    if (r.error != null) {
      _snack(r.error!);
      return;
    }
    _handle(normalizeCode(r.code!));
  }

  Future<void> _pickImage() async {
    final XFile? file;
    try {
      // Không resize ở đây: cần kiểm kích thước tệp gốc (<= 10 MB).
      file = await ImagePicker().pickImage(source: ImageSource.gallery);
    } on PlatformException {
      if (mounted) {
        _snack('Chưa có quyền truy cập ảnh. Hãy cấp quyền trong Cài đặt.');
      }
      return;
    }
    if (file == null || !mounted) return;
    final err = validateImageFile(file.name, await file.length());
    if (err != null) {
      if (mounted) _snack(err);
      return;
    }
    if (!mounted) return;
    final analyzer = MobileScannerController(autoStart: false);
    List<String> codes = [];
    try {
      final cap = await analyzer.analyzeImage(file.path, formats: _formats);
      codes = (cap?.barcodes ?? [])
          .map((b) => b.rawValue)
          .whereType<String>()
          .map(normalizeCode)
          .where((c) => c.isNotEmpty)
          .toSet()
          .toList();
    } catch (_) {
      codes = [];
    } finally {
      await analyzer.dispose();
    }
    if (!mounted) return;
    if (codes.isEmpty) {
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(content: Text('Không đọc được mã trong ảnh')),
      );
    } else if (codes.length == 1) {
      _handle(codes.first);
    } else {
      final picked = await showModalBottomSheet<String>(
        context: context,
        showDragHandle: true,
        builder: (_) => SafeArea(
          child: ListView(
            shrinkWrap: true,
            children: [
              for (final c in codes)
                ListTile(
                  key: Key('image_code_$c'),
                  title: Text(c),
                  onTap: () => Navigator.pop(context, c),
                ),
            ],
          ),
        ),
      );
      if (picked != null) _handle(picked);
    }
  }

  Widget _cameraError(MobileScannerException e) {
    final denied = e.errorCode == MobileScannerErrorCode.permissionDenied;
    return Container(
      key: const Key('camera_error'),
      color: Colors.black87,
      padding: const EdgeInsets.all(AppSpacing.xl),
      alignment: Alignment.center,
      child: Column(
        mainAxisSize: MainAxisSize.min,
        children: [
          const Icon(
            Icons.no_photography_outlined,
            color: Colors.white,
            size: 48,
          ),
          const SizedBox(height: AppSpacing.md),
          Text(
            denied
                ? 'Chưa có quyền dùng camera. Hãy cấp quyền trong Cài đặt, hoặc nhập mã thủ công.'
                : 'Không mở được camera. Bạn vẫn có thể nhập mã thủ công.',
            textAlign: TextAlign.center,
            style: const TextStyle(color: Colors.white),
          ),
          const SizedBox(height: AppSpacing.lg),
          if (denied)
            OutlinedButton(
              key: const Key('open_settings'),
              style: OutlinedButton.styleFrom(foregroundColor: Colors.white),
              onPressed: () =>
                  _settingsChannel.invokeMethod<void>('openAppSettings'),
              child: const Text('Mở cài đặt'),
            ),
        ],
      ),
    );
  }

  @override
  Widget build(BuildContext context) {
    final store = ref.watch(authProvider.select((s) => s.session?.store));
    final c = _controller;
    final cart = ref.watch(cartProvider);
    final cs = Theme.of(context).colorScheme;
    final showCart = !widget.lookupOnly && !widget.pick && _sell;
    final offline = ref.watch(offlineProvider);
    final blocked = ref.watch(offlineAgeProvider) == OfflineAge.blocked;
    return Stack(
      fit: StackFit.expand,
      children: [
        if (c != null)
          MobileScanner(
            key: const Key('camera'),
            controller: c,
            tapToFocus: true,
            onDetect: _onDetect,
            errorBuilder: (_, e) => _cameraError(e),
          )
        else
          const ColoredBox(color: Colors.black),
        SafeArea(
          child: Column(
            children: [
              SizedBox(
                key: const Key('scan_top_row'),
                height: 48,
                child: Padding(
                  padding: const EdgeInsets.symmetric(
                    horizontal: AppSpacing.lg,
                  ),
                  child: Row(
                    children: [
                      Expanded(
                        child: Align(
                          alignment: Alignment.centerLeft,
                          child: store == null
                              ? const SizedBox.shrink()
                              : Chip(
                                  key: const Key('store_chip'),
                                  avatar: CircleAvatar(
                                    radius: 6,
                                    backgroundColor: parseHexColor(store.color),
                                  ),
                                  label: Text(
                                    store.storeCode,
                                    overflow: TextOverflow.ellipsis,
                                  ),
                                ),
                        ),
                      ),
                      if (c != null)
                        ValueListenableBuilder<MobileScannerState>(
                          valueListenable: c,
                          builder: (_, v, _) =>
                              v.torchState == TorchState.unavailable
                              ? const SizedBox.shrink()
                              : SizedBox(
                                  width: 48,
                                  height: 48,
                                  child: IconButton.filledTonal(
                                    key: const Key('torch'),
                                    style: _torch
                                        ? IconButton.styleFrom(
                                            backgroundColor:
                                                cs.primaryContainer,
                                          )
                                        : null,
                                    icon: Icon(
                                      _torch ? Icons.flash_on : Icons.flash_off,
                                    ),
                                    onPressed: () async {
                                      try {
                                        await c.toggleTorch();
                                        setState(() => _torch = !_torch);
                                      } catch (_) {}
                                    },
                                  ),
                                ),
                        ),
                    ],
                  ),
                ),
              ),
              if (!widget.lookupOnly && !widget.pick)
                SizedBox(
                  height: 40,
                  width: double.infinity,
                  child: Padding(
                    padding: const EdgeInsets.symmetric(
                      horizontal: AppSpacing.lg,
                    ),
                    child: SegmentedButton<bool>(
                      key: const Key('mode_toggle'),
                      showSelectedIcon: false,
                      style: ButtonStyle(
                        tapTargetSize: MaterialTapTargetSize.shrinkWrap,
                        // Nền đặc cho đoạn chưa chọn, nếu không chữ chìm vào hình camera
                        backgroundColor: WidgetStateProperty.resolveWith(
                          (states) => states.contains(WidgetState.selected)
                              ? null
                              : cs.surface,
                        ),
                      ),
                      segments: const [
                        ButtonSegment(value: false, label: Text('Tra giá')),
                        ButtonSegment(value: true, label: Text('Bán hàng')),
                      ],
                      selected: {_sell},
                      onSelectionChanged: (s) =>
                          setState(() => _sell = s.first),
                    ),
                  ),
                ),
              const OfflineBanner(),
              Expanded(
                child: LayoutBuilder(
                  builder: (_, box) {
                    if (blocked) return const OfflineBlockedOverlay();
                    const hintH = 32.0;
                    final avail = (box.maxHeight - hintH).clamp(0.0, 240.0);
                    final side = [
                      box.maxWidth - 96,
                      240.0,
                      avail,
                    ].reduce((a, b) => a < b ? a : b).clamp(0.0, 240.0);
                    return Center(
                      child: Column(
                        mainAxisSize: MainAxisSize.min,
                        children: [
                          IgnorePointer(
                            child: Container(
                              key: const Key('scan_frame'),
                              width: side,
                              height: side,
                              decoration: BoxDecoration(
                                color: _flash?.withValues(alpha: 0.25),
                                border: Border.all(
                                  color: _flash ?? Colors.white,
                                  width: 3,
                                ),
                                borderRadius: BorderRadius.circular(16),
                              ),
                            ),
                          ),
                          SizedBox(
                            height: hintH,
                            child: Center(
                              child: Container(
                                key: const Key('scan_hint'),
                                padding: const EdgeInsets.symmetric(
                                  horizontal: AppSpacing.md,
                                  vertical: 2,
                                ),
                                color: Colors.black.withValues(alpha: 0.55),
                                child: const Text(
                                  'Đưa tem QR hoặc mã vạch vào khung',
                                  maxLines: 1,
                                  overflow: TextOverflow.ellipsis,
                                  style: TextStyle(
                                    color: Colors.white,
                                    fontSize: 14,
                                  ),
                                ),
                              ),
                            ),
                          ),
                        ],
                      ),
                    );
                  },
                ),
              ),
              Padding(
                key: const Key('scan_actions'),
                padding: const EdgeInsets.all(
                  AppSpacing.sm,
                ).copyWith(left: AppSpacing.lg, right: AppSpacing.lg),
                child: IntrinsicHeight(
                  child: Row(
                    crossAxisAlignment: CrossAxisAlignment.stretch,
                    children: [
                      _ActionButton(
                        key: const Key('manual_entry'),
                        icon: Icons.keyboard,
                        label: 'Nhập mã',
                        onPressed: blocked ? null : _manual,
                      ),
                      const SizedBox(width: AppSpacing.sm),
                      _ActionButton(
                        key: const Key('paste_code'),
                        icon: Icons.content_paste,
                        label: 'Dán mã',
                        onPressed: blocked ? null : _paste,
                      ),
                      const SizedBox(width: AppSpacing.sm),
                      _ActionButton(
                        key: const Key('pick_image'),
                        icon: Icons.image_outlined,
                        label: 'Tải ảnh lên',
                        onPressed: blocked ? null : _pickImage,
                      ),
                    ],
                  ),
                ),
              ),
              if (showCart)
                Material(
                  key: const Key('cart_bar'),
                  color: cs.surface,
                  elevation: 8,
                  child: InkWell(
                    key: const Key('cart_bar_open'),
                    onTap: () => context.push('/cart'),
                    child: SizedBox(
                      height: 72,
                      child: Padding(
                        padding: const EdgeInsets.symmetric(
                          horizontal: AppSpacing.lg,
                        ),
                        child: Row(
                          children: [
                            Text(
                              '${cart.count} món',
                              key: const Key('cart_bar_count'),
                            ),
                            const SizedBox(width: AppSpacing.sm),
                            Expanded(
                              child: FittedBox(
                                fit: BoxFit.scaleDown,
                                alignment: Alignment.centerLeft,
                                child: Text(
                                  formatVnd(cart.total),
                                  key: const Key('cart_bar_total'),
                                  style: Theme.of(context).textTheme.titleLarge
                                      ?.copyWith(
                                        fontFeatures: const [
                                          FontFeature.tabularFigures(),
                                        ],
                                      ),
                                ),
                              ),
                            ),
                            FilledButton(
                              key: const Key('cart_bar_checkout'),
                              style: FilledButton.styleFrom(
                                minimumSize: const Size(120, 56),
                              ),
                              onPressed: cart.isEmpty || offline
                                  ? null
                                  : () => context.push('/cart'),
                              child: Text(
                                offline ? 'Cần kết nối mạng' : 'Thanh toán',
                              ),
                            ),
                          ],
                        ),
                      ),
                    ),
                  ),
                ),
            ],
          ),
        ),
      ],
    );
  }
}

class _ActionButton extends StatelessWidget {
  const _ActionButton({
    super.key,
    required this.icon,
    required this.label,
    this.onPressed,
  });
  final IconData icon;
  final String label;
  final VoidCallback? onPressed;

  @override
  Widget build(BuildContext context) {
    return Expanded(
      child: FilledButton.tonal(
        style: FilledButton.styleFrom(
          minimumSize: const Size(0, 56),
          padding: const EdgeInsets.symmetric(horizontal: 4, vertical: 6),
          shape: RoundedRectangleBorder(
            borderRadius: BorderRadius.circular(12),
          ),
        ),
        onPressed: onPressed,
        child: Column(
          mainAxisSize: MainAxisSize.min,
          children: [
            Icon(icon, size: 24),
            Text(
              label,
              maxLines: 2,
              textAlign: TextAlign.center,
              overflow: TextOverflow.ellipsis,
              style: const TextStyle(fontSize: 12),
            ),
          ],
        ),
      ),
    );
  }
}

class _ManualSheet extends ConsumerStatefulWidget {
  const _ManualSheet();

  @override
  ConsumerState<_ManualSheet> createState() => _ManualSheetState();
}

class _ManualSheetState extends ConsumerState<_ManualSheet> {
  final _c = TextEditingController();
  String? _error;
  List<Product>? _matches;
  bool _matchesOffline = false;
  bool _loading = false;

  @override
  void dispose() {
    _c.dispose();
    super.dispose();
  }

  Future<void> _submit() async {
    if (_loading) return;
    final q = _c.text.trim();
    if (q.isEmpty) {
      setState(() {
        _error = 'Vui lòng nhập mã hoặc tên';
        _matches = null;
      });
      return;
    }
    setState(() {
      _loading = true;
      _error = null;
      _matches = null;
    });
    final api = ref.read(productApiProvider);
    // Thứ tự tra chính xác do API quyết định; chỉ khi 404 mới tìm theo tên.
    final service = ref.read(lookupServiceProvider);
    final r = await service.lookup(q);
    if (!mounted) return;
    if (r.kind != LookupKind.notFound) {
      Navigator.pop(context, (q, r));
      return;
    }
    try {
      // Offline: tìm tên không dấu trên kho cục bộ.
      final items = r.offline
          ? service.searchByName(q)
          : (await api.list(search: q)).items;
      if (!mounted) return;
      LookupResult found(Product p) =>
          LookupResult(LookupKind.found, product: p, offline: r.offline);
      if (items.length == 1) {
        Navigator.pop(context, (q, found(items.first)));
        return;
      }
      if (items.isEmpty) {
        Navigator.pop(context, (q, r));
        return;
      }
      setState(() {
        _loading = false;
        _matches = items;
        _matchesOffline = r.offline;
      });
    } on ApiException catch (e) {
      if (!mounted) return;
      Navigator.pop(context, (q, lookupErrorResult(e)));
    }
  }

  @override
  Widget build(BuildContext context) {
    final matches = _matches;
    return Padding(
      padding: EdgeInsets.only(
        left: AppSpacing.lg,
        right: AppSpacing.lg,
        bottom: MediaQuery.of(context).viewInsets.bottom + AppSpacing.lg,
      ),
      child: SingleChildScrollView(
        child: Column(
          mainAxisSize: MainAxisSize.min,
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            Text('Tìm sản phẩm', style: Theme.of(context).textTheme.titleLarge),
            const SizedBox(height: AppSpacing.md),
            TextField(
              key: const Key('manual_code'),
              controller: _c,
              autofocus: true,
              autocorrect: false,
              enableSuggestions: false,
              textCapitalization: TextCapitalization.none,
              onSubmitted: (_) => _submit(),
              decoration: InputDecoration(
                labelText: 'Nhập tên hoặc mã',
                hintText: 'VD: Mì Hảo Hảo hoặc SP000123',
                errorText: _error,
              ),
            ),
            const SizedBox(height: AppSpacing.md),
            FilledButton(
              key: const Key('manual_find'),
              style: FilledButton.styleFrom(
                minimumSize: const Size.fromHeight(56),
              ),
              onPressed: _loading ? null : _submit,
              child: const Text('Tìm'),
            ),
            if (matches != null)
              ListView(
                key: const Key('manual_results'),
                shrinkWrap: true,
                physics: const NeverScrollableScrollPhysics(),
                children: [
                  for (final p in matches)
                    InkWell(
                      key: Key('result_${p.id}'),
                      onTap: () => Navigator.pop(context, (
                        _c.text.trim(),
                        LookupResult(
                          LookupKind.found,
                          product: p,
                          offline: _matchesOffline,
                        ),
                      )),
                      child: ConstrainedBox(
                        constraints: const BoxConstraints(minHeight: 56),
                        child: Row(
                          children: [
                            Expanded(
                              child: Column(
                                crossAxisAlignment: CrossAxisAlignment.start,
                                mainAxisSize: MainAxisSize.min,
                                children: [
                                  Text(
                                    p.name,
                                    style: const TextStyle(
                                      fontWeight: FontWeight.bold,
                                    ),
                                  ),
                                  Text(p.code),
                                  if (p.approvalStatus == 'Pending')
                                    const ApprovalBadge(status: 'Pending'),
                                ],
                              ),
                            ),
                            Text(formatVnd(p.salePrice)),
                          ],
                        ),
                      ),
                    ),
                ],
              ),
          ],
        ),
      ),
    );
  }
}
