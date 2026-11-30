# MIGRATION_REVIEW.md — P0 旧版系统基线审查、复核与迁移方案收敛

> 首轮审查日期：2026-11-30（基于旧版 `main@af946b899dfb7546b9cf836fd9b4aab0dde02081`）
> **P0.2 复核与收敛日期**：2026-11-30（新版 `dev` 基线 `096d2584be33737e26a7f39e249f383626edcb9d`；旧版基线保持 `main@af946b899dfb7546b9cf836fd9b4aab0dde02081`，全程只读未变更）
> 结论标记：【事实】=源码/配置/测试/DDL/命令实测直接核实；【推断】=基于代码路径推导但未运行验证；【待验证】=需通过 P0.3 PoC 或后续阶段实测；【待确认】=方案/取舍需用户确认；【未执行】=本轮未开展。

---

## 1. 审查范围、参考基线及环境收口事实

### 1.1 规则依据与本轮修订范围

按顺序读取新版 `AGENTS.md`、`README.md`、`docs/CURRENT_PLAN.md`、`docs/HANDOFF.md`、`docs/DECISIONS.md` 及 `scripts/`。

【事实】本轮（P0.2）未重新进行全量源码扫描，仅围绕以下三项收口：
1. 开发环境初始化遗留问题收口（环境变量持久化与继承、SSH 443 remote、Git 身份诊断、PowerShell 7 标准化、nvm/Node.js 核查）。
2. 针对性复核原报告功能基线分类、幂等不变量 `INV-10`、第 3.4 节五项核心业务潜在缺陷、云同步协议及扫码/打印/副屏迁移建议。
3. 收敛目标技术架构、数据库迁移原则、旧版备份兼容导入方案、P0~P7 开发实施顺序、测试体系及下一轮（P0.3）关键技术验证范围。

### 1.2 环境与 Git 收口实测结果（2026-11-30 P0.2 更新）

| 项目 | 收口后实测结果 | 标记 |
| --- | --- | --- |
| 操作系统 | Windows 11 IoT 企业版 LTSC，Build 26100 | 【事实】 |
| PowerShell 7 | `pwsh 7.7.0 (Core)`；脚本统一 `#Requires -Version 7.0`、UTF-8 BOM + CRLF，不兼容 5.1 | 【事实】 |
| .NET SDK | `dotnet 10.0.404`（`global.json` 固定），另装 `9.0.321`；WPF 模板可用；NuGet `nuget.org` 已启用 | 【事实】 |
| 环境变量（User + Process） | `WANXIANG_PROJECT_ROOT`、`WANXIANG_LEGACY_ROOT`、`WANXIANG_DATA_ROOT` 已写入 `HKCU:\Environment` 持久化，并在初始化脚本内同步至当前进程 | 【事实】 |
| 数据目录与隔离 | `D:\30_Data\WanxiangPOS-Dev` 及 `dev/test/migration/backup/logs` 已创建且可写，与源码仓隔离；未删除任何已有数据 | 【事实】 |
| Git 与 Remote（SSH 443） | `git version 2.56.1.windows.1`；`origin` 已修正为 `ssh://git@ssh.github.com/miozen/wanxiang-pos.git`；`ssh -G ssh.github.com` 生效 `HostName=ssh.github.com`、`Port=443`、`User=git`、`IdentityFile=~/.ssh/id_ed25519_github`；`ssh -T` 认证通过（`Hi miozen!`）；`git ls-remote origin` 与 `git fetch origin` 通过 | 【事实】 |
| Git 用户身份 | **真实未配置**：`C:/Program Files/Git/etc/gitconfig`、`C:/Users/zen/.gitconfig`、`~/.config/git/config`、`.git/config` 及 `GIT_AUTHOR_*` 环境变量在 PowerShell 7 与 Git Bash 中均无 `user.name`/`user.email`。`Test-DevEnvironment.ps1` 已改进为通过 `git config --show-origin --get` 与环境变量如实报告来源与缺失警告，未擅自改写全局配置 | 【事实】 |
| 可选工具（nvm / Node.js） | 已安装 `Author Software\nvm` `v2.1.0-beta.17`（`NVM_HOME=C:\Users\zen\AppData\Local\Author Software\nvm`），当前默认托管 Node `v22.23.5`（`...\nvm\.nodejs\node.exe`）与 npm `10.9.9`（非 WPF 正式运行依赖） | 【事实】 |
| `Test-DevEnvironment.ps1` | 在独立进程点源初始化后运行：通过 21 / 失败 0 / 警告 1（Git 用户身份未配置）/ 未验证 0 / 不适用 0，退出码 0；旧版 PowerShell 5.1 触发 `#Requires -Version 7.0` 拦截，退出码 1 | 【事实】 |
| 旧版仓库 | 分支 `main`，HEAD `af946b899dfb7546b9cf836fd9b4aab0dde02081`（2026-10-26），工作区干净；全程严格只读 | 【事实】 |

### 1.3 审查依据与未执行边界

【事实】本轮复核基于旧版核心业务源码、Mapper、DDL 与集成测试精确代码路径；未构建/运行旧版或新版应用，未创建正式 WPF/业务工程，未设计完整数据库表结构，未访问生产库或生产云服务。

---

## 2. 旧版系统功能基线（P0.2 分类修正）

证据路径缩写（均相对 `money-pos/` 仓库根目录）：
`BE` = `money-pos/qk-money-app/money-app-biz/src/main/java/com/money/`
`MIG` = `money-pos/qk-money-app/money-app-biz/src/main/resources/db/migration/`
`TEST` = `money-pos/qk-money-app/money-app-biz/src/test/java/com/money/`
`WEB` = `money-pos-web/`
`CLOUD` = `omnia-cloud/`

状态口径说明：**已实现** = 源码（及对应测试）完整实现且当前基线无明显缺失；**已实现，运行待验证** = 源码已实现但本轮及历史均缺运行态/真机/联调验证；**部分实现** = 存在明确功能缺口或未闭环；**未实现** = 仅存在占位/表结构而无业务实现；**已废弃** = 历史残留配置/模块，实际已停用或被替代。

| 业务域 | P0.2 修正状态 | 主要证据 | 复核说明 |
| --- | --- | --- | --- |
| 登录/用户/角色/权限 | 已实现 | `SysAuthController.java`、`SysUserController.java`、`SysRoleController.java`、`SysPermissionController.java`；`SysAuthControllerIntegrationTest.java` | 登录/登出/动态路由/刷新令牌完整；菜单由后端下发 |
| 商品/品牌/分类/规格/价格 | 已实现 | `GmsGoodsController.java`、`GmsBrandController.java`、`GmsGoodsPriceService`、`PosSkuLevelPrice` | 品牌等级价由 `pos_sku_level_price` 支撑（存在品牌券开关口径差异见 3.4） |
| 库存/流水/调整 | 已实现 | `GmsInventoryController.java`、`GmsStockCommandService.java` | 入库/盘点/出库/套餐原子扣减与返库；另存 `gms_inventory_doc` 与 `gms_inventory_order` 两套单据 |
| 收银工作台/购物车/统一计价 | 已实现 | `PosController.java`、`PosCalculationEngine.java` | 试算、正式结算、延迟提货均走统一计价入口 |
| 套餐/优惠/支付/结算 | 已实现（含已知缺陷） | `GmsGoodsComboService.java`、`CheckoutOrchestrator.java` | 套餐按自身售价计价、子品按配方扣库；存在找零归一化被覆盖缺陷（见 3.4 #1） |
| 订单/退款/售后 | 已实现（含已知缺陷） | `OmsOrderController.java`、`OmsOrderRefundServiceImpl.java`、`RefundStateGuard.java` | 含全退/部分退；存在部分退升级全退不清零缺陷（见 3.4 #3） |
| 会员档案/等级/资产 | 已实现 | `UmsMemberController.java`、`UmsMemberAssetController.java`、`UmsMemberImportController.java` | 双等级轨：`pos_member_level` 与 `ums_member_brand_level` |
| 会员券/整单券 | **已实现（存在红冲缺陷；`EXPIRED` 为预留枚举）** | `PosMemberCoupon`、`MemberSettlementCommandService.java:68-113`、`MemberRefundCommandService.java:41-56`、`UmsMemberRechargeService.java:97-202` | **修正原“部分实现”误判**：业务上无券有效期设计，`pos_coupon_rule`/`pos_member_coupon` 无过期时间字段，`CouponStatusEnum.EXPIRED` 仅为预留枚举值，发券/核销/订单退款回补均已实现；但充值发券红冲 `voidRecharge` 存在无来源单号盲删缺陷（见 3.4 #5） |
| QUANTITY / AMOUNT / TARGET 权益 | 已实现 | `PosController.java:76-167`、`UmsMemberBenefitController.java`、`MemberBrandBenefitLedgerService.java` | 购买/提货/补差/退款/等级只升不降/取消审计均已实现；AMOUNT 仅整单退款与 TARGET 不自动降级为已确认业务规则 |
| 财务/看板/报表（含快照） | **已实现（历史遗留空表 `rpt_asset_daily_summary` 未启用）** | `FinanceWaterfallOrderQueryService.java`、`FinanceOrderPaymentQueryService.java`、`HomeDailySummaryWriter`、`GmsTurnoverSnapshotCommandServiceImpl` | **修正**：`oms_daily_summary`（首页快照）与 `gms_turnover_warning_snapshot`（周转快照）均有定时与命令写入方；`rpt_asset_daily_summary` 全仓仅见 `V1.0.0:3999` 建表 DDL，无任何读写调用，属历史废弃/未启用预留表，非财务核心缺口 |
| 系统设置/本地备份恢复 | **已实现，运行待验证** | `SysBackupController.java`、`SysBackupService.java:74-317`、`SysPrintConfigController.java`、`SysStrategyController.java` | 备份 ZIP 生成与影子库恢复有完整源码，但无真实 ZIP 生成/恢复自动化测试；打印/钱箱真机仍待实测 |
| 云端会员查询与同步 | **已实现，运行待验证** | Java 端：`UmsMemberCloudSyncController.java`、`MemberCloudSyncDispatcher.java`、`MemberCloudSyncOutboxService.java`、`MemberCloudSyncRequestFactory.java`、`HttpsMemberCloudSyncPublisher.java`；云端：`CLOUD/apps/worker/src/index.js`、`CLOUD/migrations/d1/*` | **修正原“部分实现”误判**：Java 端职责是 Outbox + HTTPS+HMAC 发布与本机管理，不负责对外会员查询 REST；查询网页与 Telegram 入口在 `omnia-cloud` Worker + D1 中实现。本地与云端已有单元测试/契约测试，端到端生产连通性待联调验证 |
| 定时任务 | **已实现（Spring `@Scheduled`）；`xxl-job-admin` 已废弃** | `SysBackupTask.java`、`HomeDailySnapshotRefreshTask.java`、`GmsTurnoverSnapshotRefreshTask.java`、`MemberCloudSyncDispatcher.java` | **修正**：`xxl-job-admin` 为游离未聚合模块，配置仅残留在 `application-dev.yml`，实际全部使用 Spring `@Scheduled` |
| 字典/多语言/本地存储/OSS | 已实现（七牛 OSS、Redis **已废弃**） | `SysDictController.java`、`LocalOSS.java`、`money-app-biz/pom.xml:45-84` | Redis 与七牛依赖在 `pom.xml` 中已注释，实际以本地存储为主 |
| 省市区/客显/硬件/操作日志 | 已实现，运行待验证（日志按域分散） | `ProvincesController.java`、`CommonController.java`、`PosPrinterService.java`、`WEB/main.cjs` | 小票与钱箱通过 `PrintServiceLookup.lookupDefaultPrintService()` 发送原始 ESC/POS 字节；操作日志按订单/会员/权益各域分散记录 |

---

## 3. 核心业务规则、不变量修正与五项缺陷复核

### 3.1 统一计价与金额顺序（延续原结论）

【事实】`PosCalculationEngine.java:40-200` 固定顺序：
1. `initContext`：取商品快照、会员品牌等级、满减券规则；
2. `calculateBasePrices`：原价 → 品牌等级会员价 → 倒挂回落（会员价不得高于原价）→ 单品券封顶（`min(等级券额×数量, 零售-会员)` 且 `>=0`，放弃券归零）；
3. `dispatchSettlementTrack`：汇总实际扣券额 `actualCouponDeduct` 与店铺让利 `waivedCouponAmount = max(0, privilege - coupon)`；
4. `calculateMarketingDeduct`：按 `isDiscountParticipable == 1` 会员小计校验满减门槛（`threshold * count`）并线性抵扣（`discount * count`），校对手工优惠上限 `memberAmount - voucherDeduct`，计算 `finalPay = max(0, memberAmount - voucherDeduct - manualDeduct)`；
5. `formatScale`：统一 `setScale(2, RoundingMode.HALF_UP)`。

### 3.2 保留业务设计边界（不得误判为缺陷）

【已确认规则，P0.2 明确保留】
- **`AMOUNT` 权益仅支持整单退款**：`MemberAmountBenefitService.refund()`（`:104-129`）对单次金额权益提货单仅支持整单冲回（核对 `items` 不支持部分退）。新版沿用该业务规则，不做重新设计。
- **`TARGET` 会员等级只升不降，退款不自动降级**：`MemberBrandBenefitLedgerService.activateTierIfHigher()`（`:243-263`）仅在目标等级 `rankValue` 高于当前等级时晋升；订单退款时 `markRefundReviewRequired()`（`OmsOrderRefundServiceImpl.java:72, 119`）仅记录 `REFUND_REVIEW_REQUIRED` 复核审计日志，不自动降级。新版沿用该规则。
- **单店架构下退款幂等键无需多租户隔离**：旧版 `oms_refund_idempotent` 主键为 `(req_id, biz_type)`（`MIG/V1.0.3:5-11`），业务代码固定写入 `tenant_id = 0L`（`RefundStateGuard.java:34`）。新版为单店本地架构，不再保留多租户幂等拆分复杂度，保留 `(req_id, biz_type)` 唯一键即可。

### 3.3 业务不变量（P0.2 修正 INV-10 等幂等语义）

保留 `INV-01 ~ INV-09`、`INV-11 ~ INV-14`（详见原基线及第 3.1 节），**重点修正 `INV-10`（幂等业务不变量不得混为一谈）**：

| 场景 | 实际幂等机制与依据 | 重复请求业务语义 |
| --- | --- | --- |
| **普通/延迟提货结算** | `CheckoutOrchestrator.java:61-67`、`CheckoutOrderService.java:37-51`、`uk_order_request_no` | **幂等成功回放**：按 `reqId` 查询已有订单与支付快照，跳过校验/扣库/扣资产，原样返回同一 `SettleResultVO`。 |
| **订单整单/部分退款** | `OmsOrderRefundServiceImpl.java:52,57-61,85`、`RefundStateGuard.java:29-47`、`oms_refund_idempotent(req_id, biz_type)`、`CheckoutIntegrationTest.java:222-235` | **防重拒绝**：先插入 `(req_id, biz_type)` 唯一键记录；重复请求触发唯一键冲突或状态 CAS 失败时，直接抛出 `POS_REFUND_REPEAT`（错误码 `20009`），**不回放成功**，不重复退库/退资。 |
| **会员权益账本与提货业务** | `MemberBrandBenefitLedgerService.java:61-63,80-81,99-101,119-120,190,203`；`DeferredQuantityPickupService.java:80-81`；`MemberAmountBenefitService.java:47-48,68-69,109` | **分层语义**：权益购买与提货按 `reqId` **幂等回放**已有单号/权益 ID；账本原子变更（`changeQuantity/changeAmount/contributeTarget/markRefundReviewRequired/cancelTargetPlan`）按 `(right_id/plan_id, request_no)` **幂等跳过**；`AMOUNT` 提货退款在单据非 `COMPLETED` 时**防重拒绝**（提示已退款不能重复退款）。 |

- 修正后的 **INV-10**：结算与会员权益购买/提货按业务请求号实现幂等结果回放（账本层按 `request_no` 幂等跳过不重记账）；订单退款及已退款权益提货单按幂等键与状态守卫执行防重拒绝（如返回 `POS_REFUND_REPEAT`），绝不产生二次副作用。

### 3.4 五项核心业务潜在缺陷针对性复核结论

| 编号 | 问题项 | 实际代码执行路径 | 成立前置条件 | 实际业务影响与定性 | 现有测试覆盖 | 新版迁移建议与后续验证用例 |
| --- | --- | --- | --- | --- | --- | --- |
| **D-01** | **支付找零归一化结果被覆盖** | `CheckoutOrchestrator.java:74` 先调 `pricingService.calculate()` → `CheckoutPricingService.normalizePayments()`（`:52,55-105`）算好 `changeAmount`、`netReceived` 与现金行分摊；随后 `:78` 调用 `paymentService.preProcessPayments()`（`CheckoutPaymentService.java:33-71`）新建 `NormalizedPaymentResult` 覆盖上下文，将 `changeAmount` 强制置 0、`netAmount = originalAmount`，最终 `handlePayment()`（`:130-133`）将虚高 `net_amount` 与 `change_allocated=0` 写入 `oms_order_pay`。 | 任一实付总额 > 应收总额的现金找零交易（`CheckoutModal.vue:282-291,366-392` 前端会把含找零现金输入额提交给后端）。 | **【真实缺陷】** 非现金超额虽在 `:78-80` 已拦截不造成余额多扣，但 `oms_order_pay.net_amount` 含了找零、`change_allocated` 恒为 0，导致 `OmsOrderPayMapper.getDailyPaySummary`（`:24`）及交接班 `getShiftPayStats`（`:40`）现金净额虚高，订单详情（`OmsOrderServiceImpl.java:169-177`）找零显示为 0。 | **无覆盖**：`CheckoutIntegrationTest:113,138` 仅测足额 `24.00` 付 `24.00`；`OmsOrderPayMapperIntegrationTest` 仅直测 Mapper。 | **建议**：新版合并支付码规范化与找零分摊为单一原子步骤，严禁覆盖找零。<br>**用例**：纯现金溢付找零；非现金+现金混合溢付（找零仅归现金）；非现金单独溢付拦截；交接班净现金校验。 |
| **D-02** | **满减金额超过会员金额时的优惠计算边界** | `PosCalculationEngine.calculateMarketingDeduct()`（`:178-194`）：先算 `maxAllowedManual = memberAmount - voucherDeduct`（`:178`），当 `manualDeduct > maxAllowedManual` 抛 `POS_MANUAL_DISCOUNT_EXCEED`（`:179-181`）；否则 `finalPay = memberAmount - voucherDeduct - manualDeduct`，小于 0 时静默 clamp 为 0（`:187`）。 | 满减券规则错误配置为 `discountAmount > thresholdAmount`（或叠加多张导致 `voucherDeduct > memberAmount`）。正常“满 20 减 5”不触发。 | **【潜在风险 / 规则边界缺口】** 当 `voucherDeduct > memberAmount` 且收银员未填手工优惠（`manualDeduct = 0`）时，`0 > 负数` 成立，误报“手工优惠超限”拦截合法结算；规则创建也缺 `discount <= threshold` 校验。 | **无边界覆盖**：仅测正常 `20减5`（`CheckoutPricingBenefitQueryServiceIntegrationTest:69-71`）。 | **建议**：明确 `maxAllowedManual = max(0, memberAmount - voucherDeduct)`；在满减规则配置侧校验 `0 < discountAmount <= thresholdAmount`；保持 `manualDeduct >= 0` 与 `finalPay >= 0`。<br>**用例**：`voucherDeduct > memberAmount` 且 `manualDeduct = 0`；`manualDeduct < 0` 拒绝；`manualDeduct == maxAllowedManual` 得 `0.00`；超限拦截。 |
| **D-03** | **部分退款升级整单退款时金额字段未清零** | `OmsOrderRefundServiceImpl.returnGoods()`（`:115,122`）调 `OmsOrderMapper.applyPartialRefund()`（`:16-27`）按明细成交价 `goods_price * qty` 扣减 `final_sales_amount`、`cost_amount`、`coupon_amount`、`actual_coupon_deduct`（未扣 `use_voucher_amount`/`manual_discount_amount`/`waived_coupon_amount`），随后 `checkAndUpgradeToFullRefund()`（`:41-45`）仅改 `status = 'REFUNDED'`，未调 `updateRefundStatusToFull()`（`:29-39`）。 | 订单经多次部分退货退完所有商品；尤其当订单使用过整单满减券（`use_voucher_amount > 0`）、手工优惠（`manual_discount_amount > 0`）或余额支付时。 | **【真实缺陷】** ① 明细成交价之和 = `member_amount` > 实付 `final_sales_amount`，分次全退完后 `final_sales_amount` 会被扣成**负数**，直接破坏瀑布流 `FinanceWaterfallOrderQueryService`（`:34-35`）净收入与退款额；② 满减券未回补且 `use_voucher_amount`/`waived_coupon_amount` 未清零；③ `RefundAssetHelper.processPartialReturnAsset`（`:42-48`）不退余额，升级 `REFUNDED` 后余额也不会退回。 | **无升级覆盖**：`CheckoutIntegrationTest:239` 仅测 3 退 1；`FinanceFeatureIntegrationTest:593` 为手工插入 `finalSalesAmount=0` 的 `REFUNDED` 行。 | **建议**：在迁移契约中锁定规则（需用户确认口径：禁止带整单优惠/余额订单分次部分退，或按实付占比分摊退款并于全部退清时封顶归零 + 对称回补剩余资产/券）。<br>**用例**：含满减/手工优惠/余额的订单分次退清至全退，核对 `final_sales_amount >= 0`、券/余额/消费额及财务瀑布流。 |
| **D-04** | **品牌券开关与统一计价引擎可能不一致** | `GoodsPosFacade.posSearchGoods()`（`/gms/goods/pos-search`，`:40,48-64`）读取 `sys_brand_config.coupon_enabled`，关闭或未配置时将展示 `levelCoupons` 归零；**但实际收银前端** `BottomConsole.vue:257,270` 与 `usePosStore.js:335,354` 调的是 `/pos/goods`（`PosServiceImpl.listGoods()` → `PosGoodsCatalogQueryService:29-49`），**且统一计价引擎** `PosCalculationEngine` → `CheckoutGoodsQueryService.findByIds()`（`:32-57`）**均未读取 `coupon_enabled`**。 | 某品牌 `coupon_enabled = false`（或未建配置行）但 `pos_sku_level_price.member_coupon` 仍存非零历史值或 Excel 导入值。 | **【潜在一致性风险】** 存在 `/gms/goods/pos-search` 与 `/pos/goods` 两套搜索口径，且搜索过滤与计价引擎脱节；若底表存在脏 `member_coupon`，`/gms/goods/pos-search` 展示为 0 而收银台实际试算与结算仍会扣券。 | **仅测局部**：`GoodsPosFacadeIntegrationTest:86-129` 仅测了 `GoodsPosFacade`，未测 `/pos/goods` 与 `PosCalculationEngine`。 | **建议**：新版消除两套商品搜索入口，由统一商品定价查询与计价引擎一致读取 `coupon_enabled`（并在价格配置保存/导入时保持一致）。<br>**用例**：`coupon_enabled=false` 或缺失配置但底表 `member_coupon > 0` 时，商品查询、试算与正式结算均得 `actualCouponDeduct = 0`。 |
| **D-05** | **VOUCHER 红冲可能误删其他订单对应的券** | **必须区分两条路径**：① POS 消费订单退款 `MemberRefundCommandService.restoreVouchers()`（`:41-56`）通过 `pos_member_coupon.order_no` 精确回补，**无误删问题**；② 充值/发券红冲 `UmsMemberRechargeService.voidRecharge()`（`:165-202`）对应的 `pos_member_coupon` 表（`V1.0.0:525-538`）**无来源充值单号字段**，红冲仅查 `ums_member_log` 得张数 `targetQuantity`，校验会员**全部** `UNUSED` 券总张数（未按 `rule_id` 过滤），然后无序执行 `DELETE ... WHERE member_id=? AND status='UNUSED' LIMIT targetQuantity`（`:194-197`）。 | 同一会员有多笔 `TYPE_VOUCHER` 发券记录（同规则或不同 `rule_id`），且已消费部分券后红冲某笔充值单。 | **【真实缺陷（充值发券红冲路径）】** 只要总剩余 `UNUSED` 张数 `>= targetQuantity`，`voidRecharge` 就会盲删其他充值单甚至其他 `rule_id` 的未使用满减券。 | **无覆盖**：`UmsMemberRechargeServiceIntegrationTest:67-119` 仅测 `BALANCE` 充值/撤销，未测 `TYPE_VOUCHER` 充值与红冲。 | **建议**：新版 `pos_member_coupon` 增加 `source_order_no` 字段；历史旧数据无来源单号时按 `rule_id + get_time` 窗口辅助核查；发券红冲严格按 `source_order_no`（且至少限定 `rule_id`）全批校验未核销后再作废/删除。<br>**用例**：同一会员连续两笔购券（含不同 `rule_id`）并消费其中一笔的部分券后，红冲各笔充值单不得误删另一笔或异规则券。 |

---

## 4. 目标技术架构与外部集成收敛（待确认方案）

【待确认】本轮收敛目标架构方向如下，待方案确认与 P0.3 PoC 验证后写入正式 `ARCHITECTURE.md`：

### 4.1 总体架构：单店模块化单体桌面应用

- **技术栈**：Windows 原生桌面应用、**.NET 10**、**WPF**、**MVVM**、**SQLite**，优先采用 **EF Core** 与 **EF Core Migrations**。
- **评估的核心工程结构**（避免细碎类库与过度抽象）：

| 工程 | 核心职责 | 依赖方向 | 组织原则 |
| --- | --- | --- | --- |
| `WanxiangPOS.Domain` | 领域实体、枚举、业务不变量、统一计价引擎、定点金额与 `AwayFromZero` 舍入语义、领域异常 | 无外部框架依赖（不依赖 EF Core / SQLite / WPF） | 按业务子域组织（Trade/Goods/Member/Benefit/System），不按 Java 逐类翻译 |
| `WanxiangPOS.Application` | 用例编排（结算/退款/盘点/权益/交接班/备份对账/云同步协议）、查询 DTO、事务与写入协调边界 | 仅依赖 `Domain` | 仅在跨基础设施边界必需时定义接口，不为分层制造多余接口与重复模型 |
| `WanxiangPOS.Infrastructure` | EF Core `DbContext` & Migrations、SQLite 单写者写入协调与热备、本地 `assets/` 存储、Windows 打印队列/ESC-POS 适配、HTTPS+HMAC 云同步客户端、旧备份 SQL 解析导入 | 依赖 `Application`、`Domain` | 使用 EF Core 与成熟 SQLite 能力，不自研 ORM 或迁移框架 |
| `WanxiangPOS.Desktop` | WPF 主窗口与客显第二窗口、MVVM ViewModel/View、快捷键与扫码框焦点管理、DI 组合根、进程内后台定时任务（替换 `@Scheduled`）、本机日志 | 依赖 `Application`、`Infrastructure`、`Domain` | 保留收银肌肉记忆，进程内状态同步替代 WebSocket |
| `WanxiangPOS.Domain.Tests` / `WanxiangPOS.IntegrationTests` | 纯领域单元测试 + 真实 SQLite 集成测试与新旧等价性测试 | 依赖对应工程 | 从 P1 起接入 CI 自动构建与测试关卡 |

- **明确不引入的技术复杂度**：微服务、ASP.NET Core 本地 Web 服务、本地 HTTP API、独立后台进程、WebSocket 主副屏通信、复杂消息总线、大量细碎独立类库。

### 4.2 云端会员查询与同步迁移方案（P0.2 收敛）

- **保留既有体系**：本地会员数据 → Outbox 同步发布 → HTTPS + HMAC-SHA256 签名 → Cloudflare Worker（`omnia-cloud`）→ D1 数据库 → 网页会员查询 / Telegram 查询。
- **核实必须继承的本地发布端契约**（`MemberCloudSyncRequestFactory.java`、`MemberCloudSyncOutboxService.java`、`MemberCloudInitialBackfillService.java`、`MemberCloudSyncDispatcher.java`、`CLOUD/apps/worker/src/index.js`）：
  1. **接口与单店分区**：`POST /internal/v1/member-snapshots:batch` 与 `:test`，请求体携带 `storeId`（默认 `"store-01"`）实现单店分区兼容。
  2. **签名与防重放**：请求头 `X-Omnia-Timestamp`（Worker 校验 ±5 分钟）、`X-Omnia-Nonce`（UUID，D1 `sync_nonces` 去重）、`X-Omnia-Body-SHA256`、`X-Omnia-Signature`（对 `POST\n<path>\n<ts>\n<nonce>\n<bodySha256>` 做 Base64 密钥 HMAC-SHA256 hex）。
  3. **隐私脱敏契约**：严禁上传明文手机号（Worker 显式拦截 `phone` 字段）；上传 `phoneHmac`、`phoneLast4Hmac`、`phoneMasked`、`nameNormalized`、`memberId`/`version` 十进制字符串（防 JS 整数溢出）、`operation`（`UPSERT`/`TOMBSTONE`）及权益余额投影。
  4. **Outbox、重试与全量修复**：业务事务内写 Outbox；每次认领最多 50 条待发记录（CAS `PROCESSING`）；`PROCESSING` 超 5 分钟自动恢复重试；失败指数退避 `min(3600s, 30s * 2^min(retries-1, 6))`；保留 `bootstrap` 游标回填（每批 `<= 1000`）与 `beginRepair` 全量修复（含软删 `TOMBSTONE`）。
- **边界**：新版优先迁移本地同步发布端，保持现有云端接口与数据契约完全兼容，不重新设计云端 Worker/D1/Telegram，不访问生产云服务。

### 4.3 界面与外设迁移建议修正（P0.2 修正）

| 外设/界面 | 原建议问题 | P0.2 修正后迁移方向 |
| --- | --- | --- |
| **扫码枪** | 原建议强制改 HID/串口监听 | **优先兼容现有键盘模拟输入方式**（`useScanner.js` 的 50ms 间隔防抖缓冲、空缓冲 Enter 结算语义），保留扫码框常驻焦点管理、Esc 关窗回焦与快捷键操作习惯；不强制改为 HID 或串口监听。 |
| **小票打印与钱箱** | 原建议预设直接本地端口调用 | 核实旧版 `PosPrinterService.java:320-326` 实际通过 **Windows 默认打印队列**（`PrintServiceLookup` + `BYTE_ARRAY.AUTOSENSE`）发送 GBK 编码 58mm ESC/POS 与开钱箱指令。新版保留自动打印/重打不开钱箱/交接班打印等业务能力，**优先评估 Windows 打印队列（`winspool.Drv` RAW 直通）与其他连接方式（USB/串口/网口）**，不预先强制直连。 |
| **副屏客显** | 已基本合理，进一步明确 | 保留原客显业务状态机（IDLE / 购物车镜像 / 结算确认 / 支付成功找零）与展示内容，采用 **WPF 第二窗口 + 进程内状态同步**，彻底移除 Electron、WebSocket 与本地 HTTP 服务。 |

---

## 5. 数据库迁移原则（P0.2 收敛）

【待确认，待 P0.3 PoC 验证后写入正式 `MIGRATION_CONTRACT.md`】

1. **金额与数量表示**：
   - C# 业务计算统一使用 `decimal`；
   - SQLite 持久化**按字段原始精度定义定点整数（`INTEGER`）**，**不将所有字段机械乘以 100**：金额类（旧库 `decimal(10,2)` / `(12,2)` / `(15,2)`）按分存储（`× 100`），数量/重量类（`decimal(10,3)`）按千分之一存储（`× 1000`）；EF Core 显式按字段精度映射。
2. **舍入语义一致性**：
   - 严格对齐 Java `RoundingMode.HALF_UP`，在 C# 使用 `MidpointRounding.AwayFromZero`（避免 C# 默认 `ToEven` 差异）；
   - 单元测试与等价性测试必须覆盖**正数、负数及 `.xx5` 边界值**（如 `1.005→1.01`、`-1.005→-1.01`）。
3. **主键与业务编号保留**：
   - 优先保留历史 `bigint` 雪花 ID/自增 ID 与历史业务单号（`REQ...`、`XS-...`、`TH...`、`RC...` 等），保障云端 `memberId`、订单明细及 `assets/` 图片关联不断裂。
4. **时间与日期语义**：
   - 单店本地桌面统一按门店本地营业时间（精确到毫秒或秒的一致 ISO-8601/本地时间戳约定）存取，确保日汇总与交接班按本地营业日分桶与旧版 `DATE(create_time)` 一致；应用层/EF Core 拦截器统一补齐 `update_time`（替代 MariaDB `ON UPDATE CURRENT_TIMESTAMP`）。
5. **MariaDB 与 SQLite 语义差异识别**：
   - 大小写不敏感排序/唯一键（用户名、单号等需显式配置 `NOCASE` 或规范化，注意中文排序差异）；
   - 无 `UNSIGNED` 原生约束（应用层 + SQLite `CHECK` 约束保障非负库存/余额）；
   - 无外键历史库下的孤儿/脏数据检查与单店 `tenant_id` 归一；JSON 字段映射校验。
6. **并发、事务与 EF Core 边界**：
   - 短事务 + 原子条件更新（`stock >= qty`、`status = 'UNUSED'` 等 CAS 受影响行数校验）+ 应用层写入协调，确保库存、会员资产、订单与退款的事务完整性；
   - **SQLite WAL 与 `busy_timeout` 仅作为并发辅助机制，不得代替业务事务与原子更新**；
   - 需在 PoC 阶段验证 EF Core 在 SQLite 上的值转换、`ExecuteUpdateAsync` 行数受影响语义、聚合 `SUM` 查询及 EF Core Migrations 表重建限制；优先采用 EF Core Migrations 与 SQLite 原生热备机制，不自研复杂框架。

---

## 6. 旧版备份兼容导入方案（P0.2 收敛）

### 6.1 方案评估：优先验证方案 A，方案 B 作备选

旧版备份 ZIP 结构已核实（`SysBackupService.java:74-317`）：`backup-manifest.json` + 单个 `mysqldump` SQL（`--single-transaction --routines --triggers --hex-blob --add-drop-table --default-character-set=utf8mb4`）+ `assets/`。

- **方案 A（首选，P0.3 优先验证可行性）**：在 .NET 内置受限格式的状态机/词法解析器直接解析旧版 `mysqldump` SQL 与 `assets/`，映射写入新版 SQLite。
  - **严格限定范围**：仅针对旧版实际 `SysBackupService` 生成格式及明确的历史兼容范围，不要求支持任意第三方 MariaDB SQL；**严禁采用简单正则替换 SQL 方言作为正式方案**。
  - **必须覆盖的技术难点**：多行 `INSERT INTO ... VALUES (...),(...);`、SQL 转义序列（`\'`、`\"`、`\\`、`\n`、`\r`、`\0`、`\Z`）、`NULL` 与空字符串 `''` 区分、UTF-8/utf8mb4 多字节及 Emoji 字符、十六进制/二进制（`0x...` / `X'...'` / `_binary`）、`DECIMAL` 按目标精度无损解析为定点整数、历史字段与版本差异。
- **方案 B（必要备选）**：仅当方案 A 在真实历史备份上遇到不可靠解析边界时，采用隔离临时 MariaDB（便携目录独立 datadir + 隔离非 9102 端口 + 只读单次导入导出）作为备选。

### 6.2 明确产品边界与安全要求

1. **完整数据迁移，非合并**：旧版备份导入为整店完整数据替换迁移，不做双库业务记录合并；不复现旧版 MariaDB 影子库（`money_pos_shadow` + `RENAME TABLE`）机制。
2. **完整恢复单元与隔离切换**：新版 SQLite 数据库 + `assets/` 作为一个完整恢复单元；先导入到隔离临时目录，完成行数/金额/链路对账校验后才允许切换。
3. **禁止触发生产云同步**：导入与切换期间禁用或隔离云同步调度，并按迁移规则处理历史 Outbox 状态，防止误推送。
4. **安全解压与失败保护**：ZIP 解压必须防路径穿越（Zip Slip）、防覆盖目标目录外文件、限制条目数与解压总大小（防 Zip Bomb）；任何步骤失败即终止并完全保护新版现有数据。
5. **切换前备份与新版备份格式**：切换前先对新版当前数据库与资源建立安全备份及一键回退路径；新版自有备份容器采用**格式版本号 + 逐文件 SHA-256 完整性校验**，暂不引入复杂数字签名体系。

---

## 7. 修订后的开发实施顺序与测试策略（P0.2 收敛）

### 7.1 P0 ~ P7 总体实施路线

修正原将“全量历史数据迁移工具”置于基础工程之前导致的模型反复返工问题，收敛为：

| 阶段 | 阶段名称 | 核心定位与关键依赖约束 |
| --- | --- | --- |
| **P0** | 迁移审查与方案收敛 | 环境收口（已完成）、规则复核（已完成）、**关键技术 PoC 验证（P0.3）**、最终架构与迁移契约确认。 |
| **P1** | 基础工程建设 | 创建 `Domain`/`Application`/`Infrastructure`/`Desktop` 及测试工程，落地 WPF/MVVM、SQLite、EF Core Migrations、CI 自动构建与测试关卡、基础打包运行能力。 |
| **P2** | 基础业务管理 | 登录与动态菜单权限、商品/品牌/分类/价格矩阵、库存、会员档案，并同步维护对应表迁移映射规则。 |
| **P3** | 普通收银交易闭环 | 购物车、统一计价、套餐、支付（修复 D-01 找零覆盖）、结算、订单、退款、小票/钱箱、挂单及 WPF 副屏。**架构上必须预留 P4 会员资产与权益接入点，严禁建设两套独立计价引擎**。 |
| **P4** | 会员资产及复杂权益 | 会员券、整单券（修复 D-05 红冲边界）、余额资产、QUANTITY / AMOUNT / TARGET 全链路（保持 AMOUNT 整单退与 TARGET 只升不降规则）。 |
| **P5** | 外围业务完善 | 财务看板/报表（`INV-12` 不重算历史快照）、系统设置、本地备份恢复（带格式版本+SHA-256）、云同步 Outbox 发布端（保持现有协议）。 |
| **P6** | 历史数据迁移及完整验收 | 正式旧版备份兼容导入工具、全库行数/金额/业务链路对账、安装包升级与全功能回归。**注：可行性已在 P0.3 提前验证，映射规则随 P2~P5 渐进维护**。 |
| **P7** | 正式切换上线 | 停业最终备份、正式数据迁移、业务对账签字、营业切换及应急回退保障。 |

### 7.2 测试体系与渐进迁移策略

- **四层测试体系**：① 核心业务单元测试（计价/舍入/不变量）；② 真实 SQLite 集成测试（并发/事务/Migrations）；③ 新旧业务等价性测试（以旧版 103 个测试的输入/预期为契约参考，随 P2~P5 逐模块转化为新版测试，不一次性机械翻译，不把旧版历史通过记录当成新版结果）；④ Windows 真机验收（扫码、打印、钱箱、双屏、断网、备份恢复）。
- **CI 关卡**：从 P1 起在 CI 中强制执行 `dotnet build` 与自动化测试，避免重演旧版 `-DskipTests`。
- **人工验收**：每阶段及每轮可运行功能交付均提供可操作的人工验收步骤与预期结果。

---

## 8. 下一轮（P0.3）关键技术验证范围与待确认事项

### 8.1 建议纳入 P0.3 的三项技术验证 PoC（仅验证，不入正式工程）

1. **PoC-1：SQLite + EF Core 并发与定点精度验证**
   - 范围：独立临时验证工程测试 WAL + `busy_timeout` + 应用层写协调下的并发扣库/扣券 CAS；`decimal` ↔ 按字段精度定点整数转换 + `AwayFromZero` 在正/负/半值边界与 Java `HALF_UP` 一致性；EF Core `ExecuteUpdateAsync` 受影响行数与事务回滚。
   - 验收标准：并发争抢零超卖、零死锁异常未捕获；正负边界舍入 100% 一致；事务回滚零脏写。
2. **PoC-2：旧版 mysqldump 备份离线解析（方案 A）验证**
   - 范围：用隔离临时实验验证状态机 SQL 解析器读取标准旧版 `mysqldump` 样本（含多行 INSERT、引号/反斜杠/控制字符转义、NULL vs `''`、utf8mb4/Emoji、`0x...` hex-blob、`DECIMAL` 精确解析）及 Zip Slip / Zip Bomb 校验。
   - 验收标准：样本转换行数、关键金额合计精确到分无误差；明确方案 A 的覆盖边界及是否需要保留方案 B（临时 MariaDB）兜底。
3. **PoC-3：WPF 双屏客显与 Windows 打印队列 ESC/POS 验证**
   - 范围：在真实 Windows 环境验证多显示器探测与 WPF 第二窗口全屏镜像；通过 Windows 打印队列（`winspool.Drv` RAW）发送 GBK 编码 ESC/POS 与开钱箱指令；验证 WPF 扫码框焦点保持与 50ms 扫码输入防抖兼容性。
   - 验收标准：双屏窗口独立显示且状态同步无卡顿；Windows 打印队列可向实际/虚拟打印机发出 RAW 字节；扫码输入与人工输入可准确区分。

### 8.2 仍需用户确认的事项

1. **Git 全局用户身份**：当前 Windows 全局 Git 配置缺失 `user.name`/`user.email`，需由用户确认实际使用的提交身份并自行执行全局配置（`wanxiang-pos` 既有提交为 `Vonzhen <halosvon@gmail.com>`，旧版 `money-pos` 为 `miozen <halosvon@gmail.com>`）。
2. **GitHub 默认分支**：仓库设置默认分支从 `master` 改回 `main`（D-007，待人工操作）。
3. **缺陷 D-01 ~ D-05 业务口径确认**：
   - D-01（找零覆写）、D-05（发券红冲盲删）明确作为真实缺陷在新版修复；
   - D-02（满减超会员额边界）、D-03（带整单优惠/余额订单的部分退货及升级全退金额口径）、D-04（`coupon_enabled` 是否统一约束计价与展示）请确认新版期望业务规则。
4. **云端 Telegram 查询是否继续随 `omnia-cloud` 保留**，以及是否可提供脱敏旧版真实备份样本用于 P0.3 PoC-2 验证（及无法覆盖时是否具备便携 MariaDB 备选环境）。
5. **是否确认本收敛方案并授权启动 P0.3 关键技术验证**（本轮到此停止，等待审核）。
