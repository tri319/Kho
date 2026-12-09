import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:intl/intl.dart';
import '../../../core/constants/api_constants.dart';
import '../../../core/providers/repository_providers.dart';
import '../../../core/theme/app_theme.dart';
import '../../../core/widgets/ai_and_automation_hub_sheet.dart';
import '../../../core/widgets/glass_widgets.dart';
import '../../../data/models/facebook_post_model.dart';
import '../../../data/models/product_model.dart';
import '../../social/providers/facebook_provider.dart';

Future<void> showProductFacebookPostSheet(
  BuildContext context,
  ProductModel product,
) {
  return showModalBottomSheet(
    context: context,
    isScrollControlled: true,
    backgroundColor: Colors.transparent,
    builder: (_) => ProductFacebookPostSheet(product: product),
  );
}

class ProductFacebookPostSheet extends ConsumerStatefulWidget {
  final ProductModel product;

  const ProductFacebookPostSheet({
    super.key,
    required this.product,
  });

  @override
  ConsumerState<ProductFacebookPostSheet> createState() =>
      _ProductFacebookPostSheetState();
}

class _ProductFacebookPostSheetState
    extends ConsumerState<ProductFacebookPostSheet> {
  final TextEditingController _captionController = TextEditingController();
  String _selectedGoal = '';
  bool _attachPhoto = true;
  bool _isGeneratingDraft = false;
  bool _isPublishing = false;
  String? _draftMeta;
  String? _errorMsg;
  FacebookPageConfigModel? _pageConfig;

  static const List<Map<String, String>> _campaignGoals = [
    {'value': '', 'label': 'Tự động tối ưu (Cận hạn / Hàng mới)'},
    {
      'value': 'Xả hàng cận hạn & Ưu đãi giá sốc',
      'label': '🔥 Xả hàng cận hạn & Ưu đãi giá sốc',
    },
    {
      'value': 'Giới thiệu hàng mới vừa về kho',
      'label': '✨ Giới thiệu hàng mới vừa về kho',
    },
    {
      'value': 'Flash Sale cuối tuần chốt đơn nhanh',
      'label': '⚡ Flash Sale cuối tuần chốt đơn nhanh',
    },
  ];

  @override
  void initState() {
    super.initState();
    _attachPhoto =
        widget.product.imageUrl != null && widget.product.imageUrl!.isNotEmpty;
    WidgetsBinding.instance.addPostFrameCallback((_) {
      if (!mounted) return;
      _initData();
    });
  }

  Future<void> _initData() async {
    try {
      final cfg = await ref.read(facebookRepositoryProvider).getConfig();
      if (mounted) {
        setState(() => _pageConfig = cfg);
      }
    } catch (_) {
      // Ignore silent pre-check error; publish endpoint reports detailed message
    }
    if (mounted) {
      await _generateDraft();
    }
  }

  @override
  void dispose() {
    _captionController.dispose();
    super.dispose();
  }

  Future<void> _generateDraft() async {
    final productId = widget.product.id;
    if (productId == null || productId <= 0) {
      setState(() => _errorMsg = 'Sản phẩm chưa có ID hợp lệ.');
      return;
    }

    setState(() {
      _isGeneratingDraft = true;
      _errorMsg = null;
    });
    try {
      final draft = await ref
          .read(facebookConfigProvider.notifier)
          .generateDraft(
            productId: productId,
            campaignGoal: _selectedGoal.isEmpty ? null : _selectedGoal,
          );
      if (!mounted) return;
      setState(() {
        _captionController.text = draft.caption;
        _draftMeta = draft.usedAi
            ? 'AI (${draft.modelUsed})'
            : 'Mẫu chuẩn KhoXR';
        _isGeneratingDraft = false;
      });
    } catch (e) {
      if (!mounted) return;
      setState(() {
        _isGeneratingDraft = false;
        _errorMsg = e.toString().replaceFirst('Exception: ', '');
      });
    }
  }

  Future<void> _publishNow() async {
    final productId = widget.product.id;
    if (productId == null || productId <= 0) {
      setState(() => _errorMsg = 'Sản phẩm chưa có ID hợp lệ.');
      return;
    }

    setState(() {
      _isPublishing = true;
      _errorMsg = null;
    });
    try {
      final res = await ref.read(facebookConfigProvider.notifier).publishPost(
            productId: productId,
            customCaption: _captionController.text.trim().isEmpty
                ? null
                : _captionController.text.trim(),
            attachPhoto: _attachPhoto,
            campaignGoal: _selectedGoal.isEmpty ? null : _selectedGoal,
          );
      if (!mounted) return;
      setState(() => _isPublishing = false);
      final navigator = Navigator.of(context);
      final messenger = ScaffoldMessenger.maybeOf(context);
      navigator.pop();
      messenger?.showSnackBar(
        SnackBar(
          content: Text(
            res.message.isNotEmpty
                ? res.message
                : 'Đã đăng bài lên Fanpage Facebook thành công!',
          ),
          backgroundColor: AppTheme.emerald,
          behavior: SnackBarBehavior.floating,
        ),
      );
    } catch (e) {
      if (!mounted) return;
      setState(() {
        _isPublishing = false;
        _errorMsg = e.toString().replaceFirst('Exception: ', '');
      });
    }
  }

  @override
  Widget build(BuildContext context) {
    final vnd = NumberFormat('#,##0', 'vi_VN');
    final bottomInset = MediaQuery.of(context).viewInsets.bottom;
    final missingConfig = _pageConfig != null &&
        (_pageConfig!.pageId.trim().isEmpty || !_pageConfig!.hasPageAccessToken);

    return Container(
      constraints: BoxConstraints(
        maxHeight: MediaQuery.of(context).size.height * 0.92,
      ),
      decoration: const BoxDecoration(
        color: AppTheme.warmCanvas,
        borderRadius: BorderRadius.vertical(top: Radius.circular(24)),
      ),
      padding: EdgeInsets.fromLTRB(14, 10, 14, 16 + bottomInset),
      child: Column(
        mainAxisSize: MainAxisSize.min,
        children: [
          Container(
            width: 42,
            height: 4,
            margin: const EdgeInsets.only(bottom: 10),
            decoration: BoxDecoration(
              color: AppTheme.textTertiary.withValues(alpha: 0.4),
              borderRadius: BorderRadius.circular(999),
            ),
          ),
          Row(
            children: [
              Container(
                width: 38,
                height: 38,
                decoration: BoxDecoration(
                  color: const Color(0xFF1877F2),
                  borderRadius: BorderRadius.circular(11),
                ),
                child: const Icon(
                  Icons.facebook_rounded,
                  color: Colors.white,
                  size: 22,
                ),
              ),
              const SizedBox(width: 10),
              const Expanded(
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Text(
                      'AI Soạn & Đăng Facebook',
                      maxLines: 1,
                      overflow: TextOverflow.ellipsis,
                      style: TextStyle(
                        fontSize: 15,
                        fontWeight: FontWeight.w800,
                        color: AppTheme.obsidian,
                      ),
                    ),
                    Text(
                      'AI tự viết bài bán hàng kèm ảnh từ kho',
                      maxLines: 1,
                      overflow: TextOverflow.ellipsis,
                      style: TextStyle(
                        fontSize: 11.5,
                        color: AppTheme.textSecondary,
                      ),
                    ),
                  ],
                ),
              ),
              IconButton(
                onPressed: () => Navigator.of(context).pop(),
                icon: const Icon(Icons.close_rounded),
              ),
            ],
          ),
          const SizedBox(height: 10),
          Flexible(
            child: SingleChildScrollView(
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  if (missingConfig)
                    Container(
                      width: double.infinity,
                      margin: const EdgeInsets.only(bottom: 10),
                      padding: const EdgeInsets.all(10),
                      decoration: BoxDecoration(
                        color: AppTheme.amberSoft,
                        borderRadius: BorderRadius.circular(12),
                      ),
                      child: Row(
                        children: [
                          const Expanded(
                            child: Text(
                              'Chưa có Page ID hoặc Token Fanpage. Hãy cài đặt trước khi đăng.',
                              style: TextStyle(
                                fontSize: 12,
                                fontWeight: FontWeight.w600,
                                color: AppTheme.warning,
                              ),
                            ),
                          ),
                          const SizedBox(width: 8),
                          TextButton(
                            key: const Key('fb_post_open_config_btn'),
                            onPressed: () {
                              final parentNavigator = Navigator.of(context);
                              final rootContext = parentNavigator.context;
                              parentNavigator.pop();
                              showAiAndAutomationHubSheet(
                                context: rootContext,
                                initialTabIndex: 2,
                              );
                            },
                            child: const Text('Cài đặt'),
                          ),
                        ],
                      ),
                    ),
                  GlassCard(
                    padding: const EdgeInsets.all(12),
                    child: Row(
                      children: [
                        Container(
                          width: 52,
                          height: 52,
                          decoration: BoxDecoration(
                            color: AppTheme.surfaceVariant,
                            borderRadius: BorderRadius.circular(10),
                          ),
                          child: ClipRRect(
                            borderRadius: BorderRadius.circular(10),
                            child: (widget.product.imageUrl != null &&
                                    widget.product.imageUrl!.isNotEmpty)
                                ? Image.network(
                                    ApiConstants.resolveImageUrl(
                                      widget.product.imageUrl,
                                    ),
                                    fit: BoxFit.cover,
                                    errorBuilder: (_, _, _) => const Icon(
                                      Icons.inventory_2_rounded,
                                      color: AppTheme.obsidian,
                                    ),
                                  )
                                : const Icon(
                                    Icons.inventory_2_rounded,
                                    color: AppTheme.obsidian,
                                  ),
                          ),
                        ),
                        const SizedBox(width: 10),
                        Expanded(
                          child: Column(
                            crossAxisAlignment: CrossAxisAlignment.start,
                            children: [
                              Text(
                                widget.product.name,
                                maxLines: 2,
                                overflow: TextOverflow.ellipsis,
                                style: const TextStyle(
                                  fontSize: 13.5,
                                  fontWeight: FontWeight.w800,
                                  color: AppTheme.obsidian,
                                ),
                              ),
                              const SizedBox(height: 3),
                              Text(
                                'SKU: ${widget.product.sku} • ${vnd.format(widget.product.price)}đ • Tồn ${widget.product.stockQuantity}',
                                maxLines: 2,
                                overflow: TextOverflow.ellipsis,
                                style: const TextStyle(
                                  fontSize: 11.5,
                                  color: AppTheme.textSecondary,
                                  fontWeight: FontWeight.w600,
                                ),
                              ),
                            ],
                          ),
                        ),
                      ],
                    ),
                  ),
                  const SizedBox(height: 10),
                  GlassCard(
                    padding: const EdgeInsets.all(14),
                    child: Column(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        DropdownButtonFormField<String>(
                          key: const Key('fb_post_goal_dropdown'),
                          initialValue: _selectedGoal,
                          isExpanded: true,
                          decoration: const InputDecoration(
                            labelText: 'Mục tiêu bài viết',
                            prefixIcon: Icon(Icons.campaign_rounded),
                          ),
                          items: _campaignGoals
                              .map(
                                (item) => DropdownMenuItem<String>(
                                  value: item['value'],
                                  child: Text(
                                    item['label']!,
                                    overflow: TextOverflow.ellipsis,
                                  ),
                                ),
                              )
                              .toList(),
                          onChanged: (val) {
                            if (val != null) {
                              setState(() => _selectedGoal = val);
                            }
                          },
                        ),
                        const SizedBox(height: 10),
                        Row(
                          mainAxisAlignment: MainAxisAlignment.spaceBetween,
                          children: [
                            Expanded(
                              child: Text(
                                _draftMeta != null
                                    ? 'Nguồn: $_draftMeta'
                                    : 'Nội dung bài đăng Facebook',
                                maxLines: 1,
                                overflow: TextOverflow.ellipsis,
                                style: const TextStyle(
                                  fontSize: 12,
                                  fontWeight: FontWeight.w700,
                                  color: AppTheme.textSecondary,
                                ),
                              ),
                            ),
                            TextButton.icon(
                              key: const Key('fb_post_generate_btn'),
                              onPressed:
                                  _isGeneratingDraft || _isPublishing
                                      ? null
                                      : _generateDraft,
                              icon: _isGeneratingDraft
                                  ? const SizedBox(
                                      width: 14,
                                      height: 14,
                                      child: CircularProgressIndicator(
                                        strokeWidth: 2,
                                      ),
                                    )
                                  : const Icon(
                                      Icons.auto_awesome_rounded,
                                      size: 16,
                                    ),
                              label: const Text('AI Soạn lại'),
                            ),
                          ],
                        ),
                        TextField(
                          key: const Key('fb_post_caption_field'),
                          controller: _captionController,
                          maxLines: 7,
                          minLines: 5,
                          decoration: const InputDecoration(
                            hintText:
                                'AI đang tạo nội dung bài đăng hoặc bạn có thể tự chỉnh sửa tại đây...',
                          ),
                        ),
                        SwitchListTile(
                          contentPadding: EdgeInsets.zero,
                          activeThumbColor: AppTheme.solarGold,
                          activeTrackColor: AppTheme.obsidian,
                          title: const Text(
                            'Đính kèm ảnh sản phẩm khi đăng',
                            style: TextStyle(
                              fontSize: 13,
                              fontWeight: FontWeight.w600,
                            ),
                          ),
                          value: _attachPhoto,
                          onChanged: (val) =>
                              setState(() => _attachPhoto = val),
                        ),
                        if (_errorMsg != null)
                          Container(
                            width: double.infinity,
                            margin: const EdgeInsets.only(bottom: 10),
                            padding: const EdgeInsets.all(10),
                            decoration: BoxDecoration(
                              color: AppTheme.errorLight,
                              borderRadius: BorderRadius.circular(10),
                            ),
                            child: Text(
                              _errorMsg!,
                              style: const TextStyle(
                                fontSize: 12,
                                color: AppTheme.error,
                                fontWeight: FontWeight.w600,
                              ),
                            ),
                          ),
                        SizedBox(
                          width: double.infinity,
                          child: ElevatedButton.icon(
                            key: const Key('fb_post_publish_btn'),
                            style: ElevatedButton.styleFrom(
                              backgroundColor: const Color(0xFF1877F2),
                              foregroundColor: Colors.white,
                              padding: const EdgeInsets.symmetric(vertical: 13),
                              shape: RoundedRectangleBorder(
                                borderRadius: BorderRadius.circular(12),
                              ),
                            ),
                            onPressed: _isPublishing || _isGeneratingDraft
                                ? null
                                : _publishNow,
                            icon: _isPublishing
                                ? const SizedBox(
                                    width: 16,
                                    height: 16,
                                    child: CircularProgressIndicator(
                                      strokeWidth: 2,
                                      color: Colors.white,
                                    ),
                                  )
                                : const Icon(Icons.send_rounded, size: 17),
                            label: Text(
                              _isPublishing
                                  ? 'Đang đăng lên Fanpage...'
                                  : 'Đăng lên Fanpage ngay',
                              style: const TextStyle(
                                fontWeight: FontWeight.w800,
                              ),
                            ),
                          ),
                        ),
                      ],
                    ),
                  ),
                ],
              ),
            ),
          ),
        ],
      ),
    );
  }
}
