# P2.3 库存 / 盘点 / 流水 —— 1:1 迁移对比清单

> 依据 `docs/DECISIONS.md` D-022（后端业务功能 1:1 复刻、逐功能对比清单、禁止未授权精简）、D-023（UI 每个切片同步做）与 D-025（UI 按当前 WPF 统一风格，不要求颜色/样式/文字逐字复刻）。
> 旧版来源全程只读：`D:\20_Projects\wanxiang-pos\money-pos`（Java/Vue）与 v1.0.14 真实备份 `MoneyPOS_备份_1796038956129.zip`。
> **状态：全部项目已于 2026-12-01 由用户裁决确认（D-024），编码已完成并人工验收通过；界面已按 D-025 统一为当前 WPF 风格，后端业务功能与数据口径未变。**

---

## 1. 范围与边界

| # | 旧版功能 | 新版计划 | 边界说明 | 状态 |
| --- | --- | --- | --- | --- |
| 1 | `gms` 进销存菜单 > 库存管理（入库 / 盘点 / 报损） | P2.3 完整实现，含界面 | 本切片核心 | 已确认（D-024） |
| 2 | `gms > stockLog` 库存流水 | P2.3 完整实现，含单号聚合弹窗 | 本切片核心 | 已确认（D-024） |
| 3 | 销售扣减 / 退款回补 / 会员提货与退回库存指令 | P3/P4 实现；本切片只定义接口与数据表，不提前编码业务 | 旧版在 `GmsStockCommandService`，属交易链路，不在本切片；对比清单保留以防遗漏 | 已确认（D-024） |
| 4 | `gms > analysis` 进销存财报 / 周转预警 | **纳入 P2.3**，按旧版完整复刻 | D-024：用户"其余全部按旧版复刻"，旧版既有功能不得精简或后移 | 已确认（D-024） |
| 5 | 遗留双轨表 `gms_inventory_order` / `_detail` | 保留表映射供 P6 导入，不实现功能 | 旧版 `GmsInventoryOrderServiceImpl` **无任何调用点**，无 PENDING→COMPLETED 状态机实际使用；忠实复刻 = 旧版无功能则不新增功能 | 已确认（D-024） |
| 6 | `GmsGoodsStockService.updateStock` 手工改库存（不写流水） | **新版必须写流水**（用户明确变更，不走红冲）；单据类型另定 `MANUAL` | D-024：手工改库存要写流水，这是唯一获许可的行为变更 | 已确认（D-024） |

---

## 2. 数据库表映射

| # | 旧版行为 | 新版实现（计划） | 差异与依据 | 状态 |
| --- | --- | --- | --- | --- |
| 2.1 | `gms_inventory_doc(id,doc_no,doc_type,total_qty,total_amount,operator,remark,create_by,create_time,update_by,update_time,tenant_id)`；`doc_no` 唯一 | `inventory_doc` 同字段语义；`tenant_id` 去除（D-017 已许可）；金额 ×100 定点整数；`doc_no` 唯一 | 技术适配：定点整数 + 单店去租户 | 已确认（D-024） |
| 2.2 | `gms_inventory_doc_item(id,doc_no,goods_id,goods_name,barcode,change_qty,cost_price,pre_stock,after_stock,...)`；`change_qty` 为 int，`pre_stock/after_stock` 为 bigint | `inventory_doc_item` 数量按 `scale=3`（×1000），保留商品名称/条码快照与前后库存 | 差异：旧版明细 int 而库存 decimal(10,3)，新版统一 scale=3；依 D-022 需确认是否改变语义 | 已确认（D-024） |
| 2.3 | `gms_stock_log(id,goods_id,goods_name,goods_barcode,type,quantity,after_quantity,order_no,remark,create_time,creator,cost_price_snapshot,impact_amount,tenant_id)`；`quantity/after_quantity decimal(10,3)` | `stock_log` 同字段；`quantity/after_quantity` ×1000，`cost_price_snapshot/impact_amount` ×100 | 技术适配：定点整数；保留全部字段含快照 | 已确认（D-024） |
| 2.4 | `gms_goods.stock decimal(10,3)`、`avg_cost_price`、`last_purchase_price` | 沿用 P2.2 `product.stock`（×1000）、`avg_cost_price`/`last_purchase_price`（×100） | 无差异，直接复用 | 已确认（D-024） |
| 2.5 | 旧版 5 种单据类型前缀：`RK`(入库)/`PD`(盘点)/`BS`(报损)/`XS-`(销售)/`TH`(退货)/`MP-`(会员提货)/`MPR-`(会员提货退回) | 全部保留原前缀与 `doc_type` 字符串 | 无差异 | 已确认（D-024） |

---

## 3. 后端行为对比（`GmsInventoryDocServiceImpl.executeDoc` 等）

| # | 旧版行为 | 新版实现（计划） | 差异与依据 | 状态 |
| --- | --- | --- | --- | --- |
| 3.1 | `@Transactional(rollbackFor=Exception.class)` 覆盖单据全流程；明细空抛「单据明细不能为空」 | 同一短事务（写协调器），相同错误文案 | 无差异 | 已确认（D-024） |
| 3.2 | 单号 `前缀 + yyyyMMddHHmmss + 4 位随机`；操作人取安全上下文，匿名→`System` | 同规则；操作人取 `CurrentUserSession`，未登录→`System` | 技术适配：认证源不同，输出相同 | 已确认（D-024） |
| 3.3 | 入库：进价必须非 null 且 ≥0；`qty<=0` 跳过；`changeQty=qty`；`actionCostPrice=price` | 同校验与取值 | 无差异 | 已确认（D-024） |
| 3.4 | 入库 WMA：`preStock>0` 时 `newAvg=(preAvgPrice*preStock+price*qty)/(preStock+qty)`，`HALF_UP` 保留 2 位；否则 `=price`；同时更新 `avg_cost_price` 与 `last_purchase_price` | 同公式，用 `PosMath.RoundHalfUp(..., MoneyScale)` 对齐 Java `HALF_UP` | 无差异（D-014 已定精度口径） | 已确认（D-024） |
| 3.5 | 入库/盘点库存用 `stock = stock + changeQty` 直接加，`afterStock=preStock+changeQty`（不回读） | 同方式，SQLite 条件更新保证非零影响 | 技术适配：SQLite 条件更新替代 MySQL SQL 片段 | 已确认（D-024） |
| 3.6 | 盘点：`changeQty=(int)(qty-preStock)`，0 跳过；成本取均价、**不重算**；流水 type=`CHECK`，数量可正负 | 同规则；数量差按旧版 `(int)` 强转截断后落库 | D-024：int 截断按旧版忠实复刻，不改为保留小数 | 已确认（D-024） |
| 3.7 | 报损：CAS `WHERE stock>=qty`，影响 0 行抛「当前库存不足，无法报损！」；回读 `afterStock`，`preStock=afterStock-changeQty`；`changeQty=-qty`；流水 type=`OUTBOUND` | 用 SQLite 条件更新 `WHERE stock>=qty` 实现同等 CAS；同错误文案与 type | 技术适配 | 已确认（D-024） |
| 3.8 | 流水：`type=docType`、`quantity=changeQty`、`afterQuantity=(int)afterStock`、`costPriceSnapshot=actionCostPrice`、`impactAmount=actionCostPrice*changeQty`、`orderNo=docNo` | 同字段同算法；`afterQuantity` 按旧版 `(int)` 强转截断 | D-024：int 截断忠实复刻 | 已确认（D-024） |
| 3.9 | 主单 `totalQty=Σ|changeQty|`、`totalAmount=ΣimpactAmount`；无有效变化抛「单据无实质性数量变化，无需提交！」 | 同规则同文案 | 无差异 | 已确认（D-024） |
| 3.10 | 商品不存在抛「商品不存在，ID: 」；0 价入库前端二次确认、后端允许 | 同文案与允许规则 | 无差异 | 已确认（D-024） |
| 3.11 | 销售/退款/会员提货的 `buildLog` **未设** `costPriceSnapshot/impactAmount`（流水这两列为空） | 本切片不实现该链路；P3/P4 复刻时按旧版保留"留空"行为 | D-024：忠实复刻，不修正 | 已确认（D-024） |
| 3.12 | 手工 `GmsGoodsStockService.updateStock` 改库存**不写流水/单据** | **新版必须写流水**：新增 `MANUAL` 流水，记录变动数量、结余、成本快照、资产影响；不走红冲 | D-024：用户明确要求手工改库存写流水（唯一获许可的变更） | 已确认（D-024） |

---

## 4. 界面操作与布局对比（D-023：每个切片同步做；D-025：仅作操作路径参考，UI 按当前统一风格）

> 2026-12-01 UI 风格收口：以下旧版视觉与文案仅作操作路径/信息项参考。新版已按 D-025 统一为当前 WPF 风格——白色卡片、浅灰底、中性表头、蓝色主操作按钮、纯文本页签/列名，移除 emoji 与旧版多色强调；业务字段、列序、操作步骤和确认节点保持不变。表中"同文案/同样式"表述以本说明为准。

### 4.1 入库页 `views/gms/inventory/inbound/index.vue`

| # | 旧版行为 | 新版实现（计划） | 差异与依据 | 状态 |
| --- | --- | --- | --- | --- |
| 4.1.1 | 三段纵向卡片；顶部 Aim 图标 + SmartGoodsSelector（半宽，占位"请使用扫码枪滴入商品条码，或拼音联想点选"）+ 主按钮"录入商品"+ 灰字"支持扫码枪连续极速扫码，同商品自动叠加数量" | WPF 同三段布局、同文案、同控件顺序 | 无差异 | 已确认（D-024） |
| 4.1.2 | 表格空态"等待扫描进货..."；列序：序号/条码/商品名称/当前库存(info 标签)/本次进价(元)(数字框 min0 精度2 步0.1)/进货数量(数字框 min1)/小计(元)(红粗体￥)/操作("移除")；无合计行 | 同列序、同控件、同样式语义 | 无差异 | 已确认（D-024） |
| 4.1.3 | 底部：备注框（占位"如：中秋节旺旺大礼包补货"）+"共计进货 N 件"(蓝)+"总额：￥X"(红)+主按钮"确认入库"（空表禁用） | 同布局与文案 | 无差异 | 已确认（D-024） |
| 4.1.4 | 0 价确认"您有商品的本次进价为 0 元，确定要继续入库吗？"（标题"提示"，按钮"继续入库"/"我回去改改"）；未找到"未找到条码为 X 的普通商品！请先在商品库建档。"；成功"🎉 进货入库成功！库存已自动更新！" | 同文案（WPF MessageBox） | 无差异 | 已确认（D-024） |
| 4.1.5 | 同商品扫码自动叠加数量 | 同交互 | 无差异 | 已确认（D-024） |

### 4.2 盘点页 `views/gms/inventory/check/index.vue`

| # | 旧版行为 | 新版实现（计划） | 差异与依据 | 状态 |
| --- | --- | --- | --- | --- |
| 4.2.1 | 同三段；顶部黄色 Aim 图标 + 选择器 + warning 按钮"定位商品" + 提示"输入货架上的【实际数量】，系统将直接用该数量覆盖账面库存" | 同布局与文案 | 无差异 | 已确认（D-024） |
| 4.2.2 | 表格列：序号/条码/商品名称/系统账面库存(info 大标签)/差异(盈亏)(qty−currentStock，+/绿 −/红 0/灰)/货架实际数量(数字框 min0 大号)/操作(移除) | 同列序、差异实时计算与配色 | 无差异 | 已确认（D-024） |
| 4.2.3 | 默认 qty=库存；重复添加提示"该商品已在下方列表中，请直接修改实际数量" | 同行为 | 无差异 | 已确认（D-024） |
| 4.2.4 | 底部"本次共盘点 N 款商品"(黄) + warning"确认覆盖库存"；必弹确认"盘点后，系统的库存将被强制替换为【货架实际数量】，此操作不可逆，确定执行吗？"（"盘点确认"，"确定覆盖"/"再核对一下"） | 同文案与强制确认 | 无差异 | 已确认（D-024） |
| 4.2.5 | 成功"🎉 盘点完成！库存已按实际数量修正！" | 同文案 | 无差异 | 已确认（D-024） |

### 4.3 报损页 `views/gms/inventory/outbound/index.vue`

| # | 旧版行为 | 新版实现（计划） | 差异与依据 | 状态 |
| --- | --- | --- | --- | --- |
| 4.3.1 | 同三段；红色 Delete 图标 + 选择器 + danger"定位坏件" + 提示"记录过期或破损的商品，系统将自动扣减库存并核算损失金额" | 同布局与文案 | 无差异 | 已确认（D-024） |
| 4.3.2 | 表格列：序号/条码/商品名称/当前库存/成本进价(元)(数字框)/报损数量(数字框 min1 max=库存)/损失小计(元)(￥)/操作(移除) | 同列序与约束 | 无差异 | 已确认（D-024） |
| 4.3.3 | 底部"报损原因"框（必填，"如：过期扔掉 / 包装破损 / 鼠咬"）+"共计报损 N 件"+"共计亏损：- ￥X"(红)+danger"确认扣减" | 同布局与文案 | 无差异 | 已确认（D-024） |
| 4.3.4 | 校验：原因空"请务必填写报损原因（如：过期），方便日后查账"；超量"报损数量不能超过当前账面库存！"；零库存"该商品当前库存为 0，无需报损！"；确认"即将扣除这批报损商品的库存，并计入亏损成本，确认提交吗？"（"报损确认"，"确认报损"/"取消"） | 同文案与校验顺序 | 无差异 | 已确认（D-024） |
| 4.3.5 | 成功"报损完成！库存已扣减！" | 同文案 | 无差异 | 已确认（D-024） |

### 4.4 商品选择器 `SmartGoodsSelector`（三页共用）

| # | 旧版行为 | 新版实现（计划） | 差异与依据 | 状态 |
| --- | --- | --- | --- | --- |
| 4.4.1 | `el-autocomplete`，聚焦不触发、隐藏 loading；搜索 `GET /pos/goods?barcode=`（名称/条码/拼音）；下拉行：商品名粗体 + 灰色(条码) + 红色￥售价 + 库存标签"存:N"（≤0 红/否则绿） | WPF 组合框 + 搜索，同列信息、同配色语义 | 无差异 | 已确认（D-024） |
| 4.4.2 | `mode=report`：选中回填条码并 emit search；回车精确 1 条自动选中、多条"匹配到多个商品，请在列表中手动选择"、0 条"未找到该商品条码" | 同交互与文案 | 无差异 | 已确认（D-024） |

### 4.5 流水页 `views/gms/stockLog/index.vue`

| # | 旧版行为 | 新版实现（计划） | 差异与依据 | 状态 |
| --- | --- | --- | --- | --- |
| 4.5.1 | 筛选顺序：SmartGoodsSelector("搜商品名称 / 条码 / 拼音") → 单号输入框"搜关联单号" → 类型下拉"过滤变动类型"（SALE/RETURN/INBOUND/CHECK/SCRAP/MEMBER_PICKUP/MEMBER_PICKUP_RETURN 七项彩色标签） | 同筛选顺序与选项 | 无差异 | 已确认（D-024） |
| 4.5.2 | 主表列：发生时间/商品名称/商品条码/变动类型/变动数量(+绿 −红)/结余库存/关联单号(可点链接)/备注说明；按时间倒序 | 同列序、同配色、同排序 | 无差异 | 已确认（D-024） |
| 4.5.3 | 后端无单号聚合；前端点单号弹窗，按 `orderNo` 请求 `GET /gms/stockLog?orderNo&size=500` 聚合 | 同逻辑（后端接口 + 前端弹窗） | 无差异 | 已确认（D-024） |
| 4.5.4 | 弹窗标题"📊 {采购入库单/盘点单/报损单/会员提货单/会员提货退回单}审计 - 单号"，宽 900；顶栏显示"本次合计盈亏"=ΣimpactAmount（绿+/红-） | 同标题映射、同合计 | 无差异 | 已确认（D-024） |
| 4.5.5 | 明细列：#/商品信息(名称+条码)/成本快照/数量变动/资产影响(盈亏)/备注；脚注"* 成本快照记录了变动发生时的移动加权平均单价（入库除外，记录为录入价）。" | 同列与脚注 | 无差异 | 已确认（D-024） |

### 4.6 库存分析 / 周转预警（D-024 纳入 P2.3，按旧版复刻）

**4.6.1 进销存财报** `GmsStockAnalysisServiceImpl#getStockAnalysisReport`

| # | 旧版行为 | 新版实现（计划） | 差异与依据 | 状态 |
| --- | --- | --- | --- | --- |
| 4.6.1.1 | 页面标题"进销存财报与盈亏审计"，副标题"全局追踪商品流转轨迹，自动核算因报损、盘亏导致的资产流失金额"；筛选：商品选择器 + 日期区间（快捷 最近7天/本月至今/上个月）+ "执行深度审计" + "导出 Excel" | 独立菜单页，同标题/副标题/筛选/按钮 | 无差异 | 已确认（D-024） |
| 4.6.1.2 | 多级表头：商品基础档案(审计标的物/国际条码)｜资产入库阵营(采购入库/售后退回)｜业务出库(销售卖出)｜风控与非正常损耗(报损销毁/盘点盈亏)｜财务核算指标(期间净变动/进货成本价/资产流失总额)；合计行首列"全盘总计"，红底粗体 | 同表头分组、同列序、同合计行样式 | 无差异 | 已确认（D-024） |
| 4.6.1.3 | 默认日期 `today-29` 至 `today`，`create_time >= start@00:00:00 && <= end@23:59:59`；关键字匹配 `goods_name LIKE% OR goods_barcode LIKE%`；`GROUP BY goods_id`，名称/条码取 MAX；结果按 `netChangeQty` 降序 | 同口径同排序 | 无差异 | 已确认（D-024） |
| 4.6.1.4 | `inboundQty/returnQty/saleQty/scrapQty = SUM(CASE WHEN type=... THEN ABS(quantity) ELSE 0 END)` | 同公式 | 无差异 | 已确认（D-024） |
| 4.6.1.5 | `checkQty = SUM(CASE WHEN type='CHECK' THEN quantity ELSE 0 END)`（**保留正负号**，不取 ABS） | 同公式 | 无差异 | 已确认（D-024） |
| 4.6.1.6 | `netChangeQty = SUM(quantity)` 对所有 type 无条件累加（含 OUTBOUND/MEMBER_PICKUP 等），各明细列不可加总核对 | **按旧版复刻该不一致口径**，不修正 | D-024：其余按旧版复刻 | 已确认（D-024） |
| 4.6.1.7 | 映射时 `new BigDecimal(str).intValue()` 截断 `decimal(10,3)` 小数 | 按旧版截断 | D-024：int 截断忠实复刻 | 已确认（D-024） |
| 4.6.1.8 | `purchasePrice` 取 `gms_goods.purchase_price`（非流水成本快照），商品不存在或 null 时为 0 | 同取数 | 无差异 | 已确认（D-024） |
| 4.6.1.9 | `lossAmount = purchasePrice × (scrapQty + (checkQty<0 ? abs(checkQty) : 0))`；不扣盘点正差 | 同公式 | 无差异 | 已确认（D-024） |
| 4.6.1.10 | 导出 EasyExcel，sheet "进销存明细"，文件名 `门店进销存盈亏财报.xlsx`（前端显示名"进销存盈亏财报_YYYYMMDD.xlsx"，以旧版实际后端文件名为准需确认） | WPF 导出 CSV/XLSX，sheet 与文件名对齐 | 差异：Excel 库不同；D-024 下按旧版列/表头/数据复刻 | 已确认（D-024） |
| 4.6.1.11 | 旧版后台报损写 `type=OUTBOUND` 而非 `SCRAP`，导致报损不进"报损销毁"列 | 保持 `OUTBOUND` 写入与财报口径，不修正 | D-024：按旧版复刻 | 已确认（D-024） |

**4.6.2 周转预警** `GmsTurnoverServiceImpl`

| # | 旧版行为 | 新版实现（计划） | 差异与依据 | 状态 |
| --- | --- | --- | --- | --- |
| 4.6.2.1 | 标题"周转预警中心 (Lead Time)"；上区左右分栏(8:4)：近30天压力趋势折线图 + 高频黑榜（单选 缺货/积压，列 排名/商品名称/上榜天数）；下区双 Tab「🔥 紧急补货」「🧊 积压库存」+ 导出 | 同布局与文案 | 无差异 | 已确认（D-024） |
| 4.6.2.2 | 取数 `gms_goods LEFT JOIN oms_order_detail LEFT JOIN oms_order`，`status IN ('PAID','COMPLETED','PARTIAL_REFUNDED')`，`g.status IN ('SALE','SOLD_OUT') AND is_combo=0` | 同过滤；订单表属 P3，本切片只读对账 | 差异：新版订单表结构待 P3 定义；先按等价语义设计 | 已确认（D-024） |
| 4.6.2.3 | `sales30Days = IFNULL(SUM(CASE WHEN o.create_time>=CURDATE()-30 THEN GREATEST(od.quantity-IFNULL(od.return_quantity,0),0) ELSE 0 END),0)`；`sales90Days` 同式 | 同公式 | 无差异 | 已确认（D-024） |
| 4.6.2.4 | 阈值常量 `leadTimeDays=3`、`targetStockDays=14`、`deadStockDays=60`（可被 `sys_strategy` 覆盖，null 时兜底 3/14/60） | 同常量与覆盖机制 | 无差异 | 已确认（D-024） |
| 4.6.2.5 | 积压：`stock>0 && sales90Days==0`；`deadDays = lastSaleTime ? DAYS.between(lastSaleTime, now) : 999`；仅 `deadDays>=60` 入列，按 deadDays 降序 | 同规则 | 无差异 | 已确认（D-024） |
| 4.6.2.6 | 紧急补货：`sales30Days>0`，`dailyVelocity=sales30Days/30.0`，`safetyStock=dailyVelocity*3`，`stock<=safetyStock` 入列；`suggested=ceil(dailyVelocity*14-stock)`，`suggestedQty=max(suggested,1)`；按 stock 升序 | 同规则 | 无差异 | 已确认（D-024） |
| 4.6.2.7 | 趋势/黑榜：`gms_turnover_warning_snapshot`（近30天，升序），返回 dates(MM-dd)、replenishCounts、deadStockCounts、topReplenishFreq、topDeadStockFreq；黑榜按 goodsName 累加次数取前 20 | 同统计；快照表与 5 分钟定时刷新 | 无差异 | 已确认（D-024） |
| 4.6.2.8 | 导出 `智能采购建议单.xlsx`（Sheet 采购明细：序号/商品名称/当前库存/建议补货量/实际采购量(空)/备注）与 `积压库存清仓单.xlsx`（Sheet 清仓明细：序号/僵尸商品名称/积压库存/滞销天数/处理方案(空)） | 同文件名、Sheet 名与列 | 无差异 | 已确认（D-024） |
| 4.6.2.9 | `lastSaleTime=MAX(o.create_time)`（下单时间非支付时间，无当日上限）；黑榜按 goodsName 聚合（同名合并/串号）；快照 Top20 取库存升序而非缺口最大 | 按旧版复刻这些口径，不修正 | D-024：其余按旧版复刻 | 已确认（D-024） |

**4.6.3 财报依赖的库存价值查询**
- `InventoryValuationQueryService` → `GmsGoodsStockService#getCurrentStockValue = SUM(stock * purchase_price) WHERE stock > 0`；按旧版复刻。

---

## 5. 权限与菜单

| # | 旧版行为 | 新版实现（计划） | 差异与依据 | 状态 |
| --- | --- | --- | --- | --- |
| 5.1 | `POST /gms/inventory/{inbound,check,outbound}` 需 `gmsGoods:edit` | Application 层校验 `goods.edit`（沿用 P2.2 映射） | 技术适配：权限码体系已按 D-017/D-020 改为 `PermissionCatalog`；语义等价 | 已确认（D-024） |
| 5.2 | `GET /gms/stockLog` **无权限校验** | 按 1:1 复刻保持无权限校验；界面入口仍由菜单权限控制 | D-024：其余全部按旧版复刻，不自行加码 | 已确认（D-024） |
| 5.3 | `GET /gms/analysis/{report,export}` 需 `gmsGoods:list` | 映射 `goods.view`（沿用 P2.2 映射） | 技术适配：权限码体系差异，语义等价 | 已确认（D-024） |
| 5.4 | 菜单 `gms(进销存) > inventory > 入库/盘点/报损`、`gms > stockLog`、`gms > analysis > 财报/周转` | **独立菜单页**（不并入商品资料窗口页签），名称与层级对应 | D-024：独立菜单页复刻 | 已确认（D-024） |

---

## 6. 用户裁决记录（D-024，2026-12-01）

用户原文："手工改库存要写流水，其余全部按旧版复刻"。逐项结论：

1. **库存分析/周转预警**：纳入 P2.3，按旧版复刻（旧版在 `gms > analysis` 下已有）。
2. **遗留双轨表**：旧版无调用点，仅保留 P6 导入映射，不实现功能。
3. **手工改库存**：改为写流水（`MANUAL`），唯一获许可的行为变更。
4. **int 截断**：盘点差异与流水结余按旧版 `(int)` 强转忠实复刻。
5. **流水查询权限**：保持无权限校验。
6. **buildLog 留空**：P3/P4 复刻时按旧版保留。
7. **界面呈现**：独立菜单页，不并入商品资料窗口页签。

**全部 7 项已裁决，清单生效，进入编码。**

---

## 7. 人工验收清单（编码完成时使用）

1. 入库：扫码/选择商品 → 填进价与数量 → 0 价确认 → 确认入库；库存与 WMA、末次进价按公式更新，流水 type=INBOUND 且 impactAmount=进价×数量。
2. 盘点：默认填入账面库存 → 修改实际数量 → 差异正负配色 → 强制不可逆确认 → 账面被覆盖，流水 type=CHECK 且成本不变。
3. 报损：原因必填、数量≤库存、零库存提示 → 确认扣减；CAS 防负，流水 type=OUTBOUND 且 impactAmount 为负。
4. 流水：四类筛选、时间倒序、单号聚合弹窗、合计盈亏与脚注均与旧版一致。
5. 界面：按当前 WPF 统一风格，确认入库/盘点/报损/流水/财报/周转/手工调整操作路径可达、信息完整即可；不要求按钮颜色、样式或文字与旧版 Vue 逐字一致（D-025）。
6. 权限：按用户确认的第 5 节口径验证。
7. 从 P2.2 既有库升级，商品与账号数据保留，迁移版本正确递增。

---

## 8. 实现落点与验证证据

- **Domain**：`Product.ApplyInbound` / `SetStockManually`、`InventoryDoc`、`InventoryDocItem`、`StockLog`、`TurnoverWarningSnapshot`；全部保留旧版单号前缀、有符号数量与 int 截断语义。
- **Application**：`InventoryManagementService` 覆盖单据、流水、财报、周转；`SearchGoodsAsync` 过滤组合商品，等价旧版 `isCombo=0`。手工改库存写 `MANUAL` 流水是 D-024 唯一变更。
- **Infrastructure**：迁移 `20261201014327_P23InventoryStock` 创建三张库存表；`20261201014839_P23TurnoverSnapshot` 创建 30 天趋势快照表；定点整数金额 `scale=2`、库存 `scale=3`。
- **Desktop**：主窗口新增独立"进销存管理"按钮；`InventoryManagementWindow` 含入库/盘点/报损/库存流水/进销存财报/周转预警/手工改库存 7 页；`SmartGoodsSelector` 提供等价联想选择能力；导出使用原生 xlsx 写出器并保留旧版 Sheet 名与列名。
- **Desktop UI 风格收口（D-025）**：白色卡片、浅灰底、中性表头、蓝色主操作按钮；移除 emoji/旧版多色强调，页签与列名改为纯文本；金额/盈亏仅保留克制的语义色。操作路径、信息项、确认节点与权限联动不变，后端业务零改动。
- **自动化测试**：新增 `P23InventoryDomainRulesTests`、`P23InventoryTests`、`P23InventoryUiTests`；全量 90/90 通过（Domain 41、Integration 31、Desktop 18），覆盖 WMA、CAS、int 截断、`MANUAL` 流水、无权限流水查询、财报公式、周转阈值与快照趋势、P2.2 库升级、XAML 加载、7 页纯文本页签结构与界面稳定性。
