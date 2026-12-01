# HANDOFF.md — 交接状态快照

> 简明快照，不复制完整汇报。正式架构见 `docs/ARCHITECTURE.md`，正式迁移契约见 `docs/MIGRATION_CONTRACT.md`。

**快照时间**：2026-11-30（P2.1 登录认证、员工账号、角色权限及门店配置）
**当前任务**：P2.1 — 已完成实现与本地验证，等待人工验收
**下一候选任务**：P2.2 — 待用户审核授权，本轮不自动开始

## 环境与仓库

- `Test-DevEnvironment.ps1`（pwsh 7.7.0）：通过 18 / 失败 0 / 警告 4 / 未验证 0 / 不适用 0，退出码 0；.NET SDK 10.0.404、Git 2.56.1、remote 为 SSH over 443，Git 身份 `miozen <halosvon@gmail.com>`
- 当前分支 `dev`；本轮接力前 HEAD 为 `613e145d7bb1a69d9181c419f2d4f4aaab2fdaa5`；本轮提交 SHA 以 `git log -1 --format=%H` 为准
- 上一工具未提交成果全部保留：正式解决方案、四核心工程、三测试工程、CI 与三份文档修改未经 reset/clean/stash 或覆盖
- 验证结束无遗留 `WanxiangPOS` / `dotnet` 进程；冒烟数据均位于仓库外 `D:\30_Data\WanxiangPOS-Dev\test\`，未进入 Git
- 旧版参考仓仍未修改；本轮未访问生产数据库或云服务

## P1 实测验收结果

- `dotnet build WanxiangPOS.sln -c Release`：成功，0 警告 / 0 错误
- `dotnet test WanxiangPOS.sln -c Release --no-build --filter "Category!=RealBackup"`：Domain 12 + Integration 10 + Desktop 8 = **30/30 通过**
- `dotnet publish ... -r win-x64 --self-contained true -o D:\30_Data\WanxiangPOS-Dev\test\p1-publish`：成功
- 发布程序冒烟（最终数据目录 `p1-smoke-final2`）：首次启动退出码 0、`WasStoreProfileBootstrapped=true`；第二实例退出码 2 且报告 `BlockedBySingleInstance=true`；同目录再次启动退出码 0 且 `WasStoreProfileBootstrapped=false`
- SQLite 实测：`store_profile` 1 行、迁移 `20261130101500_InitialCreate` 已应用、`journal_mode=wal`、`synchronous=2`、`integrity_check=ok`；日志含初始化完成与调度器安全停止记录

## P1 正式验收同步（2026-11-30 用户确认）

- 本地自动化测试 30/30 通过；GitHub Actions `46342171319` 状态 Success（分支 `dev`，提交 `728b5d0`，总时长 1m23s，1 条 Node 20 弃用非阻塞提示）
- Self-contained 发布及人工验收全部通过；P1 正式验收结论生效
- 顺带复核：4 项环境警告为 3 项 `WANXIANG_*` 已持久化但当前进程未继承 + 1 项可选 nvm/Node 非 WPF 依赖，均非阻塞；数据库热备 4 项集成测试、迁移失败保护、四工程引用边界与调度器同步释放安全性均已由 30 项测试覆盖并通过，未发现需修复的实际问题

## 本轮修复

- `BackgroundSchedulerService.StopAsync` 增加 `ConfigureAwait(false)` 并实现 `IDisposable`：修复 UI 线程同步等待调度器停止造成的退出死锁，以及 `ServiceProvider.Dispose()` 因仅实现 `IAsyncDisposable` 抛异常的问题
- 新增两项回归测试：`StopAsync` 不回投被阻塞的 UI 上下文；同步释放容器不抛异常

## 待办 / 风险门禁

- `Category=RealBackup` 真实备份专项测试尚未创建，按契约留待 P6；常规 CI 已预留过滤口径
- 实体双屏、扫码枪、打印机、钱箱真机验收继续延后至对应业务阶段，上线前必完
- P1 验收结论已同步；P2 进入授权已在 P2.1 用户指令中生效

---

## P2.1 实现与验证快照（2026-11-30）

- **业务闭环**：新增登录窗口、首登强制改密、主窗口权限菜单、员工账号管理、角色权限管理、门店基础/打印/品牌/经营策略配置、退出登录与重新登录。
- **安全实现**：PBKDF2-SHA256 密码哈希；旧版 BCrypt 哈希识别并强制重置；密码不明文落盘/写日志；权限码白名单；Application 层逐次权限校验，界面仅控制显示；内置 `admin` 与 `ADMIN` 角色不可删除/停用/改名，最后一个启用管理员不可停用。
- **持久化**：新增 `20261130110000_P21IdentityAndStoreConfig` 增量迁移，追加 `app_user`、`role`、`user_role`、`role_permission`、`print_config`、`brand_config`、`business_strategy` 及 `store_profile` 新字段；P1 库升级不覆盖门店档案。
- **迁移映射**：旧版用户/角色/权限/门店/打印/品牌/策略字段映射与业务等价性边界已写入 `docs/MIGRATION_CONTRACT.md` 第 7 节。
- **本地验证**：`dotnet build WanxiangPOS.sln -c Release` 0 警告 0 错误；`dotnet test ... --filter "Category!=RealBackup"` 共 **45/45 通过**（Domain 19、Integration 16、Desktop 10）。
- **自包含验证**：`win-x64 --self-contained true` 发布成功；`p21-smoke-1` 首次启动退出码 0，`AdminRoleCreated=true`、`AdminUserCreated=true`、当前迁移为 `20261130110000_P21IdentityAndStoreConfig`；第二实例退出码 2 且 `BlockedBySingleInstance=true`；保持运行的同目录启动退出码 0 且 `WasStoreProfileBootstrapped=false`、`AdminUserCreated=false`。
- **数据库核验**：`integrity_check=ok`；`app_user=1`、`role=1`、`user_role=1`、`print_config=1`、`business_strategy=1`；`admin` 密码哈希为 `$wx-pbkdf2$v1$100000...`，日志中未出现初始密码明文。
- **GitHub Actions**：运行 `46374874969`（分支 `dev`，提交 `fd4658c`）状态 Success，`build-and-test` 作业全部步骤通过，耗时约 1m15s；Restore、Release Build 与 `Category!=RealBackup` 自动化测试步骤均成功。

## P2.1 人工验收清单

1. 首次启动使用初始管理员 `admin` / `Admin@12345` 登录，系统必须强制进入改密界面；改为符合策略的密码后使用新密码重新登录并通过。
2. 使用错误密码、停用账号登录必须被拒绝；旧版 BCrypt 哈希账号在未重置前不得登录。
3. 管理员新增员工账号并分配角色；重复账号、非法账号、空密码与超长密码必须被拒绝；按 D-019 允许 1 到 128 位任意字符密码；新增账号首次登录必须改密。
4. 管理员停用普通员工后该账号无法登录；停用内置 `admin` 或最后一个启用管理员必须被拒绝。
5. 新增角色并仅授予“查看门店配置”；使用该角色账号登录后仅能看到门店配置菜单，直接触发员工管理、角色权限或热备操作必须被拒绝。
6. 修改角色权限后，使用对应用户退出并重新登录，菜单与业务操作权限必须一致。
7. 修改门店基础信息、小票打印配置、经营策略及品牌策略，重启程序后配置必须保留。
8. 在 P1 既有数据库目录上启动新版，门店名称、备用金与库存阈值必须保留，迁移版本升级到 `20261130110000_P21IdentityAndStoreConfig`。
9. 创建热备快照成功后应生成带 SHA-256 清单的 ZIP；无 `BackupCreate` 权限账号不得执行。
10. 退出登录后不得沿用上一用户身份；重新登录后身份与权限按新账号重建。

## P2.1 待办 / 风险门禁

- `Category=RealBackup` 真实备份专项测试仍按契约留待 P6。
- 实体双屏、扫码枪、打印机、钱箱真机验收继续延后至对应业务阶段，上线前必完。
- 未开发商品、库存、会员档案与收银交易模块；不自动进入 P2.2。

## P2.1 登录窗口裁切修复（2026-11-30 用户反馈）
- 现象：`p21-publish` 启动后登录窗口底部“退出 / 登录”按钮被裁切，用户看不到也无法点击；日志中无登录请求记录，确认不是密码校验失败。
- 修复：`LoginWindow` 改为 `SizeToContent="Height"` 并增加合理最小/最大高度，登录按钮设置 `IsDefault=True` 支持回车登录；同步修正首登改密、密码重置、员工编辑、角色编辑窗口的同类裁切风险。
- 验证：Release 构建 0 警告 0 错误；重新发布 `p21-publish` 后启动到登录界面正常；全量测试最终 45/45 通过（一次并行运行中备份回滚用例出现偶发 SQLite lock，单独重跑与全量重跑均通过）。

## P2.1 登录后退出与密码策略调整（2026-11-30 用户反馈）
- 现象：登录成功（日志出现 `用户登录成功。UserId=1, Username=admin`）并完成首登改密后，没有进入主窗口，应用直接退出。
- 根因：`App.xaml.cs` 的 `ShowMainWindow()` 在显示新主窗口前先关闭登录窗口；WPF 默认 `ShutdownMode=OnLastWindowClose` 下，最后一个窗口关闭即触发应用退出。退出登录切回登录窗口存在同类风险。
- 修复：`App.xaml` 显式设置 `ShutdownMode="OnMainWindowClose"`；`ShowMainWindow()` 与 `ShowLoginWindow()` 改为先创建、指定并显示目标窗口，再关闭旧窗口；`MainWindow` 退出登录后不再重复调用 `Close()`。
- 密码策略调整：用户明确本系统为自用软件，不应强制复杂密码。新增 D-019，取消“至少 8 位且必须包含大写、小写、数字”要求，改为允许任意字符、长度 1 到 128 位；仍禁止空密码或全空白密码，因为登录入口同样拒绝空密码。本人改密、管理员重置、新建员工账号统一适用；PBKDF2-SHA256 哈希、旧版 BCrypt 识别与强制重置、首登强制改密不变。
- 易用性：首登改密与管理员重置窗口的确认按钮设为 `IsDefault=True`，可用回车提交；界面提示同步改为“任意字符，长度 1 到 128 位”。
- 验证：Release 构建 0 警告 0 错误；全量自动化测试 45/45 通过；`win-x64 --self-contained true` 重新发布成功；最终发布包以独立数据目录自动化验证“登录 → 1 位简单密码首登改密 → 主窗口显示 → 退出登录 → 重新登录 → 主窗口显示 → 关闭主窗口退出码 0”全链路通过；`--smoke-exit` 首次启动退出码 0，第二实例退出码 2 且 `BlockedBySingleInstance=true`。
- CI：提交 `8f843ed` 对应 GitHub Actions 运行 `46379905969` 已完成，状态 `completed`、结论 `success`，`build-and-test` 通过。

## P2.1 员工账号窗口闪退修复（2026-11-30 用户反馈）
- 现象：登录并修改密码后，点击主窗口“员工账号”按钮，应用闪退；角色权限、门店配置等其他按钮正常。
- 根因：`UserManagementWindow.xaml` 的只读 `DataGrid` 中，`DataGridCheckBoxColumn` 默认按 `TwoWay` 绑定 `Enabled` / `MustChangePassword`，而这两个属性是只读的；WPF 布局阶段抛出 `InvalidOperationException`，未进入业务异常捕获，导致应用退出。
- 修复：将只读数据网格中的复选框列显式设为 `Mode=OneWay`；同步修正 `RoleManagementWindow.xaml` 与 `StoreConfigWindow.xaml` 中同类只读复选框列，避免潜在同类闪退。
- 验证：Release 构建 0 警告 0 错误；全量测试 45/45 通过；重新发布 `p21-publish` 后，界面自动化验证“员工账号管理窗口打开 → 新增员工窗口打开 → 关闭后主窗口仍在”全部通过。

## P2.1 正式验收结论（2026-11-30）
- 用户反馈：P2.1 验收通过。
- 验收范围：本文件“P2.1 人工验收清单”第 1 至 10 项，含登录/首登改密、错误与停用登录、员工账号与角色权限、门店配置持久化、P1 库升级保留、热备权限边界、退出登录身份隔离；密码策略按 D-019 执行。
- 阶段结果：P2.1 已完成并验收通过；登录窗口裁切、登录后主窗口退出、员工账号只读列绑定闪退三个用户反馈问题均已修复并回归通过。
- 质量证据：Release 构建 0 警告 0 错误；本地自动化测试 45/45 通过；`p21-publish` 自包含发布与界面链路验证通过；GitHub Actions `46382551272`（提交 `681e1d8`）Success，历史 `8f843ed`、`a459b12` 运行亦为 Success。
- 阶段边界：P2.2 未启动，等待用户明确授权；旧版项目继续保持只读，不访问生产数据库或云服务。

---

## P2.2 商品资料域实现与验证快照（2026-12-01）

- **授权与基线**：用户明确同意进入 P2.2，并提供 v1.0.14 真实备份 `MoneyPOS_备份_1796038956129.zip`（`backupTime=2026-11-30 19:42:32`，66 张表，仅少量样例数据）作为只读迁移基线；范围选择"商品资料域"。
- **业务闭环**：`GoodsManagementWindow`（商品档案/品牌档案/商品分类三页签）+ 商品/品牌/分类/套餐子品/等级价四个编辑窗口；主窗口新增"商品资料"按钮并按权限联动。
- **领域与安全**：Domain 新增 `ProductBrand`、`ProductCategory`（pid 树）、`Product`、`ProductCombo`、`SkuLevelPrice`，均提供 `Restore` 工厂保留历史主键；金额 `scale=2`、库存 `scale=3` 定点整数；新增 `goods.view`/`goods.edit` 权限码；商品所有入口 Application 层二次校验；删除保护（分类有子/有商品、品牌有商品、商品被套餐引用）。
- **D-04 落地**：`LevelPriceView.CouponEffective` 由所属品牌 `brand_config.coupon_enabled` 决定，未配置品牌按关闭处理；计价并入 P3，本切片不做收银计价。
- **持久化**：增量迁移 `20261201000917_P22GoodsCatalog` 创建 5 张商品表（定点列全部 INTEGER、含唯一索引/外键/非负 CHECK），不重建或覆盖 P1/P2.1 表；已验证从 `20261130110000_P21IdentityAndStoreConfig` 升级保留身份数据。
- **媒体资源隔离（D-020）**：商品图片/视频等媒体文件统一存 `WanxiangStorageOptions.AssetsDirectory`（独立数据目录 `assets/`），数据库仅存相对路径，随备份纳入 SHA-256 清单，不进源码仓库，防止误删除。
- **本地验证**：`dotnet build -c Release` 0 警告 0 错误；`dotnet test --filter "Category!=RealBackup"` **57/57 通过**（Domain 25、Integration 20、Desktop 12）。
- **自包含验证**：`win-x64 --self-contained true` 发布到 `p22-publish` 成功；冒烟首启退出码 0，`CurrentMigration=20261201000917_P22GoodsCatalog`、`AdminUserCreated=true`、`journal_mode=wal`、`synchronous=2`；单实例互斥实测第二实例退出码 2 且 `BlockedBySingleInstance=true`。
- **UI 全链路验证**：独立数据目录自动化验证"登录 → 1 位简单密码首登改密 → 主窗口含商品资料按钮 → 商品资料窗口打开 → 品牌页新增品牌 → 商品页新增商品 → 关闭商品窗口后主窗口仍在"全部通过。
- **Git 与 CI**：提交 `400811a` 已通过 SSH 443 推送到 `dev`（42 文件、+3901 行）；GitHub Actions 运行 `46544739337` 结论 success，`build-and-test` 作业全部步骤通过。

## P2.2 人工验收清单

1. 登录后主窗口显示"商品资料"按钮；无 `goods.view`/`goods.edit` 权限的账号看不到该按钮，直接调用商品服务被 Application 层拒绝。
2. 品牌档案：新增/编辑/删除品牌；重名品牌被拒绝；品牌下仍有商品时删除被拒绝。
3. 商品分类：按父分类 ID 建树（0 为一级）；有子分类或有商品引用的分类删除被拒绝。
4. 商品档案：新增/编辑/停用启用/删除；条码唯一；非法价格（负数）被拒绝；进价/售价、库存精度分别按 2 位/3 位保存。
5. 组合套餐：主商品需标记"组合套餐"，方可添加子品与数量；套餐含自身、数量非正、重复子品被拒绝。
6. 会员等级价：新增/编辑/删除等级价；等级码自动大写；同一商品同一等级唯一；券额生效状态随所属品牌 `coupon_enabled` 开关变化。
7. 商品图片/视频等媒体资源保存到独立数据目录 `assets/` 下，源码仓库 `git status` 不出现媒体文件；重启后商品相对路径仍可解析。
8. 从 P2.1 既有数据库目录启动新版，门店档案与账号数据保留，迁移升级到 `20261201000917_P22GoodsCatalog`。

## P2.2 待办 / 风险门禁

- 库存盘点/出入库/流水与会员档案未在本切片开发；D-04 的计价引擎并入 P3，本切片仅提供券额有效性查询。
- `Category=RealBackup` 真实备份专项测试仍按契约留待 P6。
- 实体双屏、扫码枪、打印机、钱箱真机验收继续延后至对应业务阶段，上线前必完。
- **P2.2 待人工验收，不自动进入库存/会员切片**；旧版项目保持只读，不访问生产数据库或云服务。
