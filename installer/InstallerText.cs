namespace PrototypeModern {
    internal static class InstallerText {
        // Preserve messages authored by the installer, including recovery paths and file names.
        // Framework messages are localized by Windows, independently of the selected build.
        internal static string Failure(System.Exception error) {
#if PM_ENGLISH
            if(error.TargetSite!=null && error.TargetSite.Module.Assembly==typeof(InstallerText).Assembly)
                return error.Message;
            if(error is System.Reflection.TargetInvocationException && error.InnerException!=null)
                return Failure(error.InnerException);
            int code=error.HResult;
            var win=error as System.ComponentModel.Win32Exception;
            int native=win!=null?win.NativeErrorCode:(((uint)code>>16)==0x8007?code&65535:0);
            string hint;
            switch(native) {
                case 2: case 3: hint="A required file or folder could not be found.";break;
                case 5: hint="Access denied. Check the folder permissions and try again.";break;
                case 32: case 33: hint="Another program is using the file. Close it and try again.";break;
                case 80: case 183: hint="A file or folder already exists at the destination.";break;
                case 39: case 112: hint="There is not enough free disk space.";break;
                case 206: hint="The file path is too long.";break;
                default: hint=error is System.IO.IOException?"The file operation failed.":"The operation failed.";break;
            }
            return hint+" (0x"+code.ToString("X8",System.Globalization.CultureInfo.InvariantCulture)+")";
#else
            return error.Message;
#endif
        }
#if PM_ENGLISH
        internal const string ContinueRisk="The required resources have changed and the patch may not work as expected. Continue installing?";
        internal const string LocalDone="Installation complete. Use PrototypeModern_Play.lnk in the game folder for the startup helper and automatic capture.";
        internal const string NativeDone="Installation complete. Launch the game using its existing launcher.";
        internal const string CorePartial="The engine bootstrap could not be connected. Features that require it are unverified and may be inactive.";
        internal const string VariantRestored="Restored the files saved before this installation.";
        internal const string ReviewAgain="The files changed after review. Select Install again to review the current files.";
        internal const string ResourceConflict="This file changed after installation. The new contents were preserved: ";
        internal const string BackupInvalid="A local restore copy is missing or changed: ";
        internal const string Locale="en-US";
        internal const string Title="Prototype Modern Compatibility Patch";
        internal const string WindowTitleFormat=Title+" v{0}";
        internal const string Description="Prototype Modern Compatibility Patch for Prototype (2009)";
        internal const string Install="Install";
        internal const string Restore="Restore";
        internal const string AwaitingConfirmation="Waiting for confirmation";
        internal static readonly string[] RestorePhases={
            "Checking files and backups", "Restoring launch settings", "Removing owned components",
            "Restoring game files", "Verifying restored files", "Saving restore status", "Restore complete"
        };
        internal const string Reverted="The previous state was restored.";
        internal const string RestoreUndo="Undoing restore";
        internal const string RecoveryLocation="Keep PrototypeModern.Backup and PrototypeModern.ResourceBackup. Resolve the conflict and retry Restore.";
        internal const string NoChange="The patch is already installed. No game files were changed.";
        internal const string Partial="Only part of the installation could be verified. Some required resources are missing or different.";
        internal const string RestoreInterrupted="Restore was interrupted. Some files may already have been restored. Resolve the issue and select Restore again.";
        internal const string Unchanged="No game files were changed.";
        internal static readonly string[] InstallPhases={
            "Checking required files", "Backing up game files", "Installing patch files",
            "Unpacking components", "Copying components", "Verifying components",
            "Saving installation settings", "Installation complete", "Restoring the previous state"
        };
        internal const string MissingResource="Missing installer resource: ";
        internal const string Reparse="The target is a reparse point. No changes were made: ";
        internal const string GameLocation="Place this installer in the Prototype (2009) game folder. Missing file: ";
        internal const string GameProcessPath="Close Prototype and try again. The running game path could not be verified.";
        internal const string CloseGame="Exit Prototype before installing or restoring the patch.";
        internal const string JournalInvalid="The installation record is incomplete or belongs to another version.";
        internal const string MissingBackup="The original backup is missing or has changed. Keep the backup folder for recovery.";
        internal const string ForeignModule="PrototypeModern.dll has changed since installation. It was preserved.";
        internal const string Busy="An installation or restore is already in progress in this folder.";
        internal const string LogFailed="\nThe installer could not write its log. Keep this result for your records.";
        internal const string PreviousRestored="The previous engine patch was restored.";
        internal const string RollbackIncomplete="Automatic recovery was incomplete. The installation record was retained: ";
        internal const string Installed="Installation complete. Start Prototype from Steam.";
        internal const string LayoutChanged="The engine bootstrap layout has changed. Restore with the previous installer first.";
        internal const string AlreadyInstalled="The patch is already installed. Start Prototype from Steam.";
        internal const string ForeignEngine="Steam or another patch changed the engine. Your files were preserved.";
        internal const string UnownedModule="A module with the same name exists without an ownership record. It was preserved.";
        internal const string UnownedBackup="An existing backup folder has no installation record. It was preserved.";
        internal const string RebuildMismatch="The rebuilt patch does not match the installation record.";
        internal const string StagingFailed="The staged file failed verification.";
        internal const string EngineWriteConflict="The engine changed during installation. The write was cancelled.";
        internal const string InstallVerifyFailed="The installed engine failed verification.";
        internal const string EngineInstalled="Installation complete. Start Prototype from Steam to verify gameplay.";
        internal const string EngineRollbackConflict="The engine has changed since installation. Automatic recovery stopped.";
        internal const string EngineRestored="The original engine was restored.";
        internal const string RecordKept="The transaction record was retained: ";
        internal const string Retry=" Select Install or Restore to retry.";
        internal const string RestoreConflict="The engine was modified elsewhere. Restore stopped before changing files.";
        internal const string Restored="Restore complete. The original launcher and engine are in place. Save files and personal settings were preserved.";
        internal const string NoRecord="No installation record was found. No files were changed.";
        internal const string EngineOtherPatch="Steam or another patch changed the engine. Restore stopped to preserve those changes.";
        internal const string RestoreVerifyFailed="Restore verification failed. All backups and records were retained.";
        internal const string OriginalRestored="The original engine was restored and the compatibility module was removed. Save files and personal settings were preserved.";
        internal const string InspectInput="The offline check cannot overwrite its input file.";
        internal const string ProcessPath="The process path could not be read.";
        internal const string BridgeRecord="The Steam startup repair record is invalid.";
        internal const string SteamConfigPath="The Steam configuration path in the record is invalid.";
        internal const string AppMismatch="The adjacent Steam manifest does not match this game folder.";
        internal const string OwnerMissing="The Steam manifest lacks valid client or account information. Launch this game once from Steam first.";
        internal const string GameRecordMissing="The current Steam account has no launch record for this game.";
        internal const string WrapperConflict="Another Steam launch wrapper is configured. Review the existing launch options first.";
        internal const string SteamRunningUnknown="The installer could not verify that Steam is closed. Exit Steam completely and try again.";
        internal const string CloseSteam="Exit Steam completely before selecting Install or Restore. Steam caches this game's launch options while it is running.";
        internal const string BridgeForeign="The startup helper was modified elsewhere and has been preserved.";
        internal const string OptionsEdited="This game's Steam launch options were edited after installation. Your settings were preserved.";
        internal const string OptionsRaced="Steam launch options changed during the operation.";
        internal const string ConfigRaced="The Steam configuration changed during the operation. The write was cancelled.";
        internal const string OptionsVerify="The updated Steam launch options failed verification.";
        internal const string BridgeUnowned="A startup helper already exists without an ownership record. It was preserved.";
        internal const string BridgeVerify="The installed startup helper failed verification.";
        internal const string EarlyRecord="The early startup module record is invalid. No files were changed.";
        internal const string OtherProxy="The game folder contains a different version.dll. It was preserved. Check the patch conflict first.";
        internal const string OtherEarlyBuild="The existing early startup module is from another build. Restore it with its original installer first.";
        internal const string LauncherRaced="The launcher changed during installation. Installation stopped.";
        internal const string ImportUnique="The launcher's Winsock import is ambiguous.";
        internal const string ImportLayout="The launcher's Winsock import layout has changed.";
        internal const string ImportName="The launcher's Winsock import name could not be verified.";
        internal const string LauncherLayout="This launcher has an unsupported image layout.";
        internal const string LauncherSignature="The startup function fingerprint does not match a supported build.";
        internal const string RetiredTechnique="The 0.1.1 launcher import patch was retired and cannot be generated.";
        internal const string StartupRecord="The startup patch record is invalid. No files were changed.";
        internal const string LegacyForeign="PMNet9.dll was modified elsewhere and has been preserved.";
        internal const string LegacyBackup="The launcher backup is missing or has changed. Existing files were preserved.";
        internal const string LegacyBuild="The startup module differs from its recorded build. Restore it with the original installer first.";
        internal const string LegacyChanged="Steam or another patch modified the launcher. It was preserved.";
        internal const string LegacyName="A startup patch file exists without an ownership record. It was preserved.";
        internal const string LegacyRebuild="The rebuilt startup patch differs from its record.";
        internal const string LegacyDuring="The launcher changed during installation.";
        internal const string LegacyVerify="The installed launcher failed verification.";
        internal const string LegacyJournal=" The startup transaction record was retained: ";
        internal const string LegacyRestoreConflict="The launcher was modified elsewhere. Restore stopped to preserve the changes.";
        internal const string LegacyRestoreVerify="The restored launcher failed verification.";
        internal const string PeBounds="The PE file contains an out-of-range offset.";
        internal const string Mz="The file is missing its MZ signature.";
        internal const string PeX86="An original x86 PE file is required.";
        internal const string PeLayout="This PE layout is unsupported.";
        internal const string PeAlignment="The PE alignment is invalid.";
        internal const string PeString="The PE string is invalid.";
        internal const string SectionRange="The RVA is outside a readable file section.";
        internal const string SystemImport="Missing system import: ";
        internal const string OrdinalImport="Missing ordinal import: ";
        internal const string GameExport="Missing game export: ";
        internal const string TraceSite="A startup call site has changed.";
        internal const string FunctionSignature="Unmatched or ambiguous internal function signature: ";
        internal const string UnknownBuild=". This game build requires a new profile.";
        internal const string FunctionLayout="Unsupported internal function layout: ";
        internal const string ImageLayout="This game build has an unsupported image base.";
        internal const string SectionExists="The file already has a patch section without a matching installation record.";
        internal const string EngineSigned="This signed engine requires a separate compatibility profile.";
        internal const string InitExport="The EngineInitialize export does not match its function signature.";
        internal const string HeaderSpace="The PE header has no room for another section.";
        internal const string SectionOccupied="The intended section header is already in use.";
        internal const string VdfSyntax="Unsupported Steam configuration syntax.";
        internal const string VdfQuote="The Steam configuration contains an unterminated string.";
        internal const string VdfOpen="The Steam configuration contains an unclosed block.";
        internal const string VdfClose="The Steam configuration contains an unexpected closing brace.";
        internal const string VdfFormat="The Steam configuration has an invalid format.";
        internal const string VdfDuplicate="Duplicate Steam configuration field: ";
        internal const string VdfLaunchType="The Steam launch options must be a text value.";
        internal const string VdfAccountGame="This account has no local record for Prototype. Launch the game once from Steam first.";
        internal const string CaptureArchive="The capture runtime archive is invalid.";
        internal const string CaptureRecord="The capture installation record is invalid.";
        internal const string CaptureModified="A capture file was modified. Review the file before retrying: ";
        internal const string CaptureConflict="A capture folder or configuration with the same name already exists. Review it before retrying.";
        internal const string CaptureDifferent="The installed capture runtime belongs to another version. Restore it with its matching installer first.";
#else
        internal const string ContinueRisk="所需资源存在变化，可能无法达到预期效果，是否继续安装？";
        internal const string LocalDone="安装完成。双击游戏目录中的 PrototypeModern_Play.lnk 可使用启动辅助和自动采集。";
        internal const string NativeDone="安装完成。请使用这份游戏自带的启动方式。";
        internal const string CorePartial="引擎入口未能接入，依赖该入口的功能可能未生效，实际效果需自行验证。";
        internal const string VariantRestored="已还原到本次安装前保存的本机文件。";
        internal const string ReviewAgain="检查后本地文件又有变动，请再次点击安装以查看当前资源。";
        internal const string ResourceConflict="安装后以下文件被修改，已保留新内容：";
        internal const string BackupInvalid="以下本机还原副本缺失或已改变：";
        internal const string Locale="zh-CN";
        internal const string Title="虐杀原形现代化兼容补丁";
        internal const string WindowTitleFormat=Title+"v{0}";
        internal const string Description="虐杀原形现代化兼容补丁 · Prototype 2009";
        internal const string Install="安装";
        internal const string Restore="还原";
        internal const string AwaitingConfirmation="等待确认";
        internal static readonly string[] RestorePhases={
            "正在核对文件和备份", "正在还原启动设置", "正在移除补丁组件",
            "正在还原游戏文件", "正在校验还原结果", "正在保存还原记录", "还原完成"
        };
        internal const string Reverted="已回滚到操作前的状态。";
        internal const string RestoreUndo="正在撤销本次还原";
        internal const string RecoveryLocation="请保留 PrototypeModern.Backup 和 PrototypeModern.ResourceBackup 中的恢复材料，排除冲突后重新还原。";
        internal const string NoChange="已安装，无需重复修改游戏文件。";
        internal const string Partial="仅部分安装结果通过校验。部分所需资源缺失或存在变化。";
        internal const string RestoreInterrupted="还原中断，部分文件可能已经还原。请排除上述问题后再次点击还原。";
        internal const string Unchanged="游戏文件未改变。";
        internal static readonly string[] InstallPhases={
            "正在检查所需文件", "正在备份游戏文件", "正在安装补丁文件",
            "正在解压组件", "正在复制组件", "正在校验组件",
            "正在保存安装设置", "安装完成", "正在恢复安装前的状态"
        };
        internal const string MissingResource="安装器资源缺失：";
        internal const string Reparse="目标是重解析点，未修改：";
        internal const string GameLocation="请把安装器放在《虐杀原形 1》游戏根目录。缺少：";
        internal const string GameProcessPath="无法确认游戏进程路径，请先退出游戏再操作。";
        internal const string CloseGame="请先完全退出《虐杀原形 1》，再安装或还原。";
        internal const string JournalInvalid="安装记录不完整或属于其他版本，已停止操作。";
        internal const string MissingBackup="原始备份缺失或已改变，已停止操作。请保留备份目录排查。";
        internal const string ForeignModule="PrototypeModern.dll 已被其他内容替换，已停止操作，避免覆盖或误删。";
        internal const string Busy="此目录已有安装或还原操作正在进行。";
        internal const string LogFailed="\n安装操作日志写入失败，请保留本次结果。";
        internal const string PreviousRestored="已恢复操作前的引擎补丁。";
        internal const string RollbackIncomplete="自动还原未完成，记录已保留：";
        internal const string Installed="安装完成。请从 Steam 启动游戏进行验证。";
        internal const string LayoutChanged="此版本改变了引擎引导布局，请先使用对应旧安装器还原。";
        internal const string AlreadyInstalled="已安装，无需重复修改。请从 Steam 启动游戏进行验证。";
        internal const string ForeignEngine="游戏引擎已被更新或被其他补丁修改，已停止操作。未覆盖现有文件。";
        internal const string UnownedModule="目录已有同名模块但没有本补丁安装记录，未覆盖。";
        internal const string UnownedBackup="备份目录存在，但缺少安装记录，未覆盖旧备份。";
        internal const string RebuildMismatch="补丁重建结果与记录不一致。";
        internal const string StagingFailed="暂存文件校验失败。";
        internal const string EngineWriteConflict="操作期间游戏引擎发生变化，已停止写入。";
        internal const string InstallVerifyFailed="安装后校验失败。";
        internal const string EngineInstalled="安装完成。此版运行效果待验证，请从 Steam 启动游戏。";
        internal const string EngineRollbackConflict="当前引擎内容已改变，不能自动回滚。";
        internal const string EngineRestored="已恢复原始引擎。";
        internal const string RecordKept="事务记录已保留：";
        internal const string Retry=" 请再次点击安装或还原。";
        internal const string RestoreConflict="引擎已被其他内容改变，未执行任何还原。";
        internal const string Restored="已还原启动程序与引擎，移除兼容模块。存档和个人设置保持不变。";
        internal const string NoRecord="未发现本补丁安装记录，未修改任何文件。";
        internal const string EngineOtherPatch="游戏引擎已被其他补丁或 Steam 更新改变，停止还原，以保留这些修改。";
        internal const string RestoreVerifyFailed="还原校验失败，保留所有备份和记录。";
        internal const string OriginalRestored="已还原原始引擎并移除兼容模块。存档和个人设置保持不变。";
        internal const string InspectInput="离线检查禁止覆盖输入文件。";
        internal const string ProcessPath="无法读取进程路径。";
        internal const string BridgeRecord="Steam 启动修复记录无效。";
        internal const string SteamConfigPath="记录中的 Steam 配置路径无效。";
        internal const string AppMismatch="相邻 Steam 清单与游戏目录不匹配。";
        internal const string OwnerMissing="Steam 清单缺少有效客户端或账户信息，请先从 Steam 手动启动过一次游戏。";
        internal const string GameRecordMissing="未找到当前 Steam 账户的游戏启动记录。";
        internal const string WrapperConflict="已有其他 Steam 启动包装命令，未覆盖。需先核对现有启动选项。";
        internal const string SteamRunningUnknown="无法确认 Steam 是否已退出，请先完全退出 Steam 后操作。";
        internal const string CloseSteam="请先完全退出 Steam，再点击安装或还原。Steam 运行时会缓存并重写这款游戏的启动选项。";
        internal const string BridgeForeign="启动辅助程序已被其他内容替换，未覆盖或删除。";
        internal const string OptionsEdited="这款游戏的 Steam 启动选项已被修改，未覆盖个人改动。";
        internal const string OptionsRaced="Steam 启动选项在操作期间发生变化。";
        internal const string ConfigRaced="Steam 配置在操作期间发生变化，未写入。";
        internal const string OptionsVerify="Steam 启动选项写入校验失败。";
        internal const string BridgeUnowned="目录中已有同名启动程序且无本补丁记录，未覆盖。";
        internal const string BridgeVerify="启动辅助程序写入校验失败。";
        internal const string EarlyRecord="早期启动模块记录无效，未修改文件。";
        internal const string OtherProxy="游戏目录已有其他 version.dll，未覆盖或删除。需先核对补丁冲突。";
        internal const string OtherEarlyBuild="现有早期启动模块属于不同构建，请使用对应安装器先还原。";
        internal const string LauncherRaced="操作期间启动 EXE 发生变化，未继续安装。";
        internal const string ImportUnique="启动程序 Winsock 导入不唯一。";
        internal const string ImportLayout="启动程序 Winsock 导入布局变化。";
        internal const string ImportName="启动程序缺少可确认的 Winsock 导入名称。";
        internal const string LauncherLayout="启动程序基址布局变化，需要重新分析。";
        internal const string LauncherSignature="启动函数局部指纹不匹配，未修改未知版本。";
        internal const string RetiredTechnique="0.1.1 启动 EXE 导入修改方案已撤回，禁止重新生成。";
        internal const string StartupRecord="启动补丁安装记录无效，未修改文件。";
        internal const string LegacyForeign="PMNet9.dll 已被其他内容替换，未覆盖或删除。";
        internal const string LegacyBackup="启动程序备份缺失或发生变化，保留现有文件。";
        internal const string LegacyBuild="启动模块构建与记录不同，请先使用原安装器还原。";
        internal const string LegacyChanged="启动程序已被 Steam 更新或其他补丁修改，未覆盖。";
        internal const string LegacyName="已有启动补丁同名文件但缺少记录，未覆盖。";
        internal const string LegacyRebuild="启动补丁重建结果与记录不同。";
        internal const string LegacyDuring="安装期间启动程序发生变化。";
        internal const string LegacyVerify="启动程序写入校验失败。";
        internal const string LegacyJournal=" 启动补丁事务已保留：";
        internal const string LegacyRestoreConflict="启动程序已被其他内容改变，停止还原以保留这些修改。";
        internal const string LegacyRestoreVerify="启动程序还原校验失败。";
        internal const string PeBounds="PE 文件越界。";
        internal const string Mz="缺少 MZ 标记。";
        internal const string PeX86="需要原版 x86 PE 文件。";
        internal const string PeLayout="不支持此 PE 布局。";
        internal const string PeAlignment="无效的 PE 对齐。";
        internal const string PeString="无效的 PE 字符串。";
        internal const string SectionRange="RVA 不在可读取的文件节中。";
        internal const string SystemImport="缺少系统导入：";
        internal const string OrdinalImport="缺少序号导入：";
        internal const string GameExport="缺少游戏导出：";
        internal const string TraceSite="启动调用点发生变化。";
        internal const string FunctionSignature="内部函数签名不匹配或不唯一：";
        internal const string UnknownBuild="。此游戏版本需要重新分析，未写入未知地址。";
        internal const string FunctionLayout="内部函数布局变化，需要重新适配：";
        internal const string ImageLayout="游戏映像基址布局变化，需要重新适配。";
        internal const string SectionExists="文件已有补丁节，但缺少对应安装记录。";
        internal const string EngineSigned="此引擎带有新的数字签名，需要重新适配。";
        internal const string InitExport="EngineInitialize 导出与函数签名不一致。";
        internal const string HeaderSpace="PE 文件头没有新增节空间。";
        internal const string SectionOccupied="新增节位置已被其他内容使用。";
        internal const string VdfSyntax="不支持的 Steam 配置语法。";
        internal const string VdfQuote="Steam 配置字符串未结束。";
        internal const string VdfOpen="Steam 配置括号不完整。";
        internal const string VdfClose="Steam 配置括号异常。";
        internal const string VdfFormat="Steam 配置格式异常。";
        internal const string VdfDuplicate="Steam 配置存在重复字段：";
        internal const string VdfLaunchType="Steam 启动选项不是字符串。";
        internal const string VdfAccountGame="当前 Steam 账户没有这款游戏的本地记录，请先从 Steam 手动启动过一次。";
        internal const string CaptureArchive="采集运行库文件清单无效。";
        internal const string CaptureRecord="性能采集文件的安装记录无效。";
        internal const string CaptureModified="性能采集文件已被修改，请保留并检查该文件后重试。文件名为 ";
        internal const string CaptureConflict="游戏目录中已有同名的采集目录或配置，请核对后重试。";
        internal const string CaptureDifferent="已安装的采集运行库属于另一版本，请先用该版本的安装器还原。";
#endif
    }
}
