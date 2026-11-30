# TECHNICAL_VALIDATION.md — P0.3 关键技术验证报告

> 验证日期：2026-11-30
> 验证分支：`dev`
> 运行环境：Windows 11 IoT 企业版 LTSC（Build 26100）、.NET SDK `10.0.404`（运行时 `10.0.15`）、PowerShell `7.7.0`
> 验证工程位置：`poc/`（独立临时验证工程，与未来正式 `WanxiangPOS` 业务工程隔离）
> 敏感数据隔离：真实备份 `MoneyPOS_备份_1791803272356.zip` 已移至 `WANXIANG_DATA_ROOT\migration`，未进入 Git；本报告不记录任何明文会员、手机号、密钥、业务流水或营业额数值。

---

## 一、总体验证结论汇总

| 验证域 | 验证项目 | 状态 | 核心结论 |
| --- | --- | --- | --- |
| **PoC-1** | EF Core 10 + SQLite CRUD、事务与短生命周期 `DbContextFactory` | **通过** | 20 项测试全通过；短生命周期 `IDbContextFactory` 配合显式短事务完全满足多表原子提交与异常回滚 |
| **PoC-1** | `decimal` 计算、按字段精度定点整数存储与 Java `HALF_UP` 舍入 | **通过** | `MidpointRounding.AwayFromZero` 正负边界（±0.005/±1.005/±1.2345）与 Java `HALF_UP` 一致；同一数据库支持金额 `scale=2` 与数量 `scale=3` 并存且底层为 `INTEGER` |
| **PoC-1** | 并发原子扣减、唯一键幂等、`WAL` + `busy_timeout` 与写协调 | **通过** | `WAL + busy_timeout=5000` + `SemaphoreSlim` 写协调 + 原子条件更新下 20 并发无超卖无负余额；EF Core 10 `ExecuteUpdateAsync` 支持带 `ValueConverter` 列算术更新 |
| **PoC-1** | EF Core Migrations 升级与失败回滚 | **通过** | V1→V2 数据无损升级、V3 故障事务回滚通过；P0.4 已明确遵循 EF Core 标准工具生成及 14 位时间戳命名规范（`yyyyMMddHHmmss_Name`），不再列为技术选型风险 |
| **PoC-1** | SQLite 在线热备（`BackupDatabase`）与恢复 | **通过** | 持续并发写入期间热备生成完整库，`PRAGMA integrity_check` 返回 `ok`，订单数/余量/合计完全自洽 |
| **PoC-2** | 真实旧版备份（39,238 行 / 37 张有数据表）离线直解析（方案 A）与对账 | **通过** | **正式确定方案 A，新版不依赖 MariaDB**：状态机解析器 ~1s 解析 39,238 行并完成 12 张代表性表导入临时 SQLite，行数与汇总金额 100% 精确一致，单租户归属（`tenant_id=0`）校验通过；真实备份专项测试按 P0.4 决定与常规 CI 隔离 |
| **PoC-2** | 安全解压（Zip Slip / Zip Bomb / 清单校验 / 不支持格式拦截） | **通过** | 路径穿越、解压体积超限、非 `MoneyPOS/money_pos` 清单均被拦截 |
| **PoC-3** | WPF 进程内状态同步、扫码 50ms 防抖与单屏降级逻辑 | **通过** | 4 项单元测试全通过；`PosDisplayState` 进程内同步、50ms 扫码缓冲与空缓冲结算语义已验证 |
| **PoC-3** | Self-contained `win-x64` 发布与真实启动冒烟 | **通过** | 发布包（400 文件，139.68 MB）无依赖启动并完成显示器/打印队列探测后正常退出（退出码 0） |
| **PoC-3** | Windows 打印队列枚举与 GBK RAW ESC/POS / 钱箱指令构建 | **通过（发送待真机）** | 成功枚举本机 5 个 Windows 打印队列，生成含 `ESC @`、`ESC p`（开钱箱）及 GBK 文本字节流 |
| **PoC-3** | 真实多显示器定位与热插拔、实体扫码枪、实体小票机与钱箱动作 | **待真机验证（延后至业务阶段）** | 当前验证机仅接 1 块显示器（`1920x1080`）且未接实体外设；按 P0.4 决定延后至对应业务开发阶段实机验证，正式上线前必须完成 |

---

## 二、PoC-1：SQLite + EF Core 10 技术验证详录

- **工程**：`poc/PoC1.SqliteEfCore`、`poc/PoC1.SqliteEfCore.Tests`
- **执行命令**：
  ```powershell
  dotnet test poc\PoC1.SqliteEfCore.Tests\PoC1.SqliteEfCore.Tests.csproj --logger "console;verbosity=normal"
  ```
- **实测结果**：**通过 20 / 失败 0 / 跳过 0**（耗时 ~3s）。
- **关键发现与工程建议**：
  1. **必须显式指定 `MidpointRounding.AwayFromZero`**：实测 `Math.Round(1.005m, 2)` 默认 `ToEven` 得 `1.00m`，而 `MidpointRounding.AwayFromZero` 得 `1.01m`、`-1.005m` 得 `-1.01m`，与 Java `BigDecimal.setScale(2, RoundingMode.HALF_UP)` 完全一致。
  2. **按字段精度定点整数存储可行**：通过 `DecimalToFixedIntConverter(scale)`，单价/金额（`scale=2`）与精确数量（`scale=3`）均在 SQLite 底层以 `INTEGER` 存储（`typeof()` 返回 `integer`），避免浮点误差及机械乘 100 导致的千分位截断。
  3. **EF Core 10 `ExecuteUpdateAsync` 实测可用**：带 `ValueConverter<decimal, long>` 的属性在 `Where(g => g.Stock >= qty)` 与 `SetProperty(g => g.Stock, g => g.Stock - qty)` 下可正确翻译并原子扣减；同时建议对关键并发写操作保留应用层 `SemaphoreSlim(1, 1)` 写协调器，防止 SQLite `BEGIN DEFERRED` 读写锁升级触发 `SQLITE_BUSY` 绕过 `busy_timeout`。
  4. **EF Core Migrations 命名约束与回滚**：EF Core 10 `MigrationsAssembly` 严格要求 14 位时间戳前缀（`yyyyMMddHHmmss_Name`）；实测 12 位 ID 会报 `not found`。使用 14 位 ID 后，V1→V2 数据保留升级与 V3 注入故障后的 SQLite 事务回滚（不残留半截列与迁移记录）均正常生效。
  5. **在线热备**：通过 `SqliteConnection.BackupDatabase` 在后台持续写入交易期间完成热备，`PRAGMA integrity_check` 为 `ok`，订单与库存严格自洽；正式系统应按“独立 `Pooling=False` 连接热备 + 校验完整性 + 原子替换”实现。

---

## 三、PoC-2：真实旧版备份兼容解析验证详录

- **工程**：`poc/PoC2.BackupCompat`、`poc/PoC2.BackupCompat.Tests`
- **真实备份核查**：
  - 转移前检查 `git ls-files` 与 `git log --all` 确认从未入库；已安全转移至 `WANXIANG_DATA_ROOT\migration\MoneyPOS_备份_1791803272356.zip`（SHA-256 校验前后一致：`ABDEEFBD4AEE46DFE083C8CD8D0A6E5EFC34ED6C5B9E43848FEBE6E44E260399`）。
- **执行命令**：
  ```powershell
  dotnet test poc\PoC2.BackupCompat.Tests\PoC2.BackupCompat.Tests.csproj --logger "console;verbosity=detailed"
  ```
- **实测结果**：**通过 4 / 失败 0 / 跳过 0**（耗时 ~2.1s，其中真实备份解析+导库+对账约 1s）。
- **合成用例覆盖**：多行 `INSERT`、转义字符（`\'`、`\\`、`\n`、`\r`、`\0`、`''`）、`NULL` vs 空字符串 `''`、中文+Emoji+分号/逗号、十六进制（`0x...` / `X'...'` / `_binary '...'`）、正负 `DECIMAL`、Zip Slip 路径穿越拦截、Zip Bomb 解压字节上限拦截、非目标 `backup-manifest.json` 拒绝。
- **真实备份结构与对账实测（不记录敏感业务数据）**：
  - 清单信息：`appName=MoneyPOS`、`appVersion=2.2.0`、`dbName=money_pos`、含 `assets/`（4 个图片文件）及 1 个 `money_pos.sql`（约 6.97 MB、40,702 行、43 张 `CREATE TABLE`、37 张有 `INSERT` 数据的表、总计 39,238 行记录；内部 `flyway_schema_history` 至 `V1.0.3`）。
  - **关键实测发现 1（外层包裹目录）**：真实备份 ZIP 并非直接平铺在根目录，而是包裹在一层 `temp_<uuid>/` 目录下；正式导入器必须同时兼容根目录直放与单层包裹目录。
  - **关键实测发现 2（`scale=3` 字段类型）**：真实 `gms_goods.stock` 与 `gms_stock_log.quantity`/`after_quantity` 为 `decimal(10,3)`（如 `'0.000'`），而非整数；验证了“按 `CREATE TABLE` DDL 精度或字段映射定义定点比例（scale=3 × 1000）”的必要性。
  - **关键实测发现 3（单租户归属校验）**：遍历全库含 `tenant_id` 列的表，仅观测到单一租户值（`0`），满足单店导入归属前置检查；多租户混杂包将被直接拒绝。
  - **对账结果（12 张代表性表）**：`gms_brand`（4 行）、`gms_goods`（1,805 行）、`pos_sku_level_price`（3,765 行）、`ums_member`（1,351 行）、`pos_coupon_rule`（1 行）、`pos_member_coupon`（238 行）、`oms_order`（1,839 行）、`oms_order_detail`（5,212 行）、`oms_order_pay`（1,856 行）及三张权益表（各 0 行）全部实现 **行数 100% 一致且关键金额/数量汇总误差为 0**。
- **方案选型结论（P0.4 锁定）**：**正式采用方案 A（状态机 SQL 解析器直接解析），新版不安装、不捆绑、不依赖 MariaDB**；真实备份专项测试与常规自动化测试及 CI 隔离（见 `MIGRATION_CONTRACT.md`）。

---

## 四、PoC-3：WPF 与设备集成验证详录

- **工程**：`poc/PoC3.WpfHardware`、`poc/PoC3.WpfHardware.Tests`
- **执行命令与结果**：
  1. 单元测试：`dotnet test poc\PoC3.WpfHardware.Tests\PoC3.WpfHardware.Tests.csproj --logger "console;verbosity=detailed"` → **通过 4 / 失败 0 / 跳过 0**（8.1s）。
  2. Self-contained 发布：
     ```powershell
     dotnet publish poc\PoC3.WpfHardware\PoC3.WpfHardware.csproj -c Release -r win-x64 --self-contained true -o D:\30_Data\WanxiangPOS-Dev\test\poc3-publish
     ```
     产出 400 个文件（139.68 MB）。
  3. 发布包启动冒烟：`WanxiangPOS.PoC3.WpfHardware.exe --smoke-exit D:\30_Data\WanxiangPOS-Dev\test\poc3-smoke.json` → **退出码 0**，窗口初始化、显示器探测（1 屏，单屏安全降级）、打印队列枚举（5 个）、159 字节 GBK 小票+钱箱 ESC/POS 构建、`PosDisplayState`（`PaySuccess`，找零 `7.50`）同步全部正常执行。
- **尚未真机验证项（延后至对应业务开发阶段，上线前必完）**：
  - 双屏显示器物理扩展、副屏窗口自动全屏定位及热插拔（`DisplaySettingsChanged`）响应；
  - 实体键盘模拟扫码枪快速连续扫码、聚焦恢复与快捷键联动；
  - 实体 58mm 热敏小票打印机 RAW 队列输出、中文 GBK 排版及 RJ11 钱箱弹开动作。
