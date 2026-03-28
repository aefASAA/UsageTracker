param(
    [string]$PublishDir = ".\publish\win-x64",
    [string]$OutDir = ".\dist"
)

$ErrorActionPreference = "Stop"

$projectRoot = Split-Path -Parent $PSCommandPath
$publishPath = Join-Path $projectRoot $PublishDir
$publishPath = (Resolve-Path $publishPath).Path

$outPath = Join-Path $projectRoot $OutDir
$setupPath = Join-Path $outPath "UsageTracker-Setup.exe"

$tempRoot = Join-Path $env:TEMP "UsageTrackerInstaller"
$stagePath = Join-Path $tempRoot "src"
$sedPath = Join-Path $tempRoot "UsageTracker-setup.sed"
$tempSetupPath = Join-Path $tempRoot "UsageTracker-Setup.exe"

New-Item -ItemType Directory -Path $outPath -Force | Out-Null
if (Test-Path $tempRoot) {
    Remove-Item -Path $tempRoot -Recurse -Force
}
New-Item -ItemType Directory -Path $tempRoot -Force | Out-Null
New-Item -ItemType Directory -Path $stagePath -Force | Out-Null

$appPublishFiles = Get-ChildItem -Path $publishPath -File
if ($appPublishFiles.Count -eq 0) {
    throw "No publish output files found under: $publishPath"
}

if (-not ($appPublishFiles | Where-Object { $_.Name -ieq "UsageTracker.exe" })) {
    throw "UsageTracker.exe not found in publish output: $publishPath"
}

$uninstallerProject = Join-Path $projectRoot "UsageTracker.Uninstaller\UsageTracker.Uninstaller.csproj"
if (-not (Test-Path $uninstallerProject)) {
    throw "Uninstaller project not found: $uninstallerProject"
}

$uninstallerPublishPath = Join-Path $tempRoot "uninstaller-publish"
& dotnet publish $uninstallerProject -c Release -o $uninstallerPublishPath --ignore-failed-sources | Out-Null

$uninstallerFiles = Get-ChildItem -Path $uninstallerPublishPath -File
if (-not ($uninstallerFiles | Where-Object { $_.Name -ieq "UsageTracker.Uninstaller.exe" })) {
    throw "UsageTracker.Uninstaller.exe not found in uninstaller publish output."
}

$payloadFiles = @($appPublishFiles + $uninstallerFiles) | Sort-Object Name -Unique
foreach ($payloadFile in $payloadFiles) {
    Copy-Item -Path $payloadFile.FullName -Destination (Join-Path $stagePath $payloadFile.Name) -Force
}

$installPs1Path = Join-Path $stagePath "install.ps1"
$installPs1 = @'
$ErrorActionPreference = "Stop"

Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing
[System.Windows.Forms.Application]::EnableVisualStyles()

$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$defaultAppDir = Join-Path $env:LocalAppData "Programs\UsageTracker"

$form = New-Object System.Windows.Forms.Form
$form.Text = "UsageTracker Setup"
$form.StartPosition = "CenterScreen"
$form.FormBorderStyle = "FixedDialog"
$form.MaximizeBox = $false
$form.MinimizeBox = $false
$form.ClientSize = New-Object System.Drawing.Size(640, 360)
$form.Font = New-Object System.Drawing.Font("Segoe UI", 9)

$headerPanel = New-Object System.Windows.Forms.Panel
$headerPanel.BackColor = [System.Drawing.Color]::FromArgb(192, 38, 38)
$headerPanel.Dock = "Top"
$headerPanel.Height = 72
$form.Controls.Add($headerPanel)

$titleLabel = New-Object System.Windows.Forms.Label
$titleLabel.Text = "UsageTracker Installation Wizard"
$titleLabel.ForeColor = [System.Drawing.Color]::White
$titleLabel.Font = New-Object System.Drawing.Font("Segoe UI", 12, [System.Drawing.FontStyle]::Bold)
$titleLabel.AutoSize = $true
$titleLabel.Location = New-Object System.Drawing.Point(18, 14)
$headerPanel.Controls.Add($titleLabel)

$subtitleLabel = New-Object System.Windows.Forms.Label
$subtitleLabel.Text = "Choose install options and click Install."
$subtitleLabel.ForeColor = [System.Drawing.Color]::White
$subtitleLabel.AutoSize = $true
$subtitleLabel.Location = New-Object System.Drawing.Point(20, 42)
$headerPanel.Controls.Add($subtitleLabel)

$pathLabel = New-Object System.Windows.Forms.Label
$pathLabel.Text = "Install location:"
$pathLabel.AutoSize = $true
$pathLabel.Location = New-Object System.Drawing.Point(18, 94)
$form.Controls.Add($pathLabel)

$pathTextBox = New-Object System.Windows.Forms.TextBox
$pathTextBox.Location = New-Object System.Drawing.Point(18, 116)
$pathTextBox.Size = New-Object System.Drawing.Size(500, 26)
$pathTextBox.Text = $defaultAppDir
$form.Controls.Add($pathTextBox)

$browseButton = New-Object System.Windows.Forms.Button
$browseButton.Text = "Browse..."
$browseButton.Location = New-Object System.Drawing.Point(526, 114)
$browseButton.Size = New-Object System.Drawing.Size(96, 30)
$form.Controls.Add($browseButton)

$desktopCheckBox = New-Object System.Windows.Forms.CheckBox
$desktopCheckBox.Text = "Create desktop shortcut"
$desktopCheckBox.AutoSize = $true
$desktopCheckBox.Location = New-Object System.Drawing.Point(22, 160)
$desktopCheckBox.Checked = $true
$form.Controls.Add($desktopCheckBox)

$launchCheckBox = New-Object System.Windows.Forms.CheckBox
$launchCheckBox.Text = "Launch UsageTracker after install"
$launchCheckBox.AutoSize = $true
$launchCheckBox.Location = New-Object System.Drawing.Point(22, 188)
$launchCheckBox.Checked = $true
$form.Controls.Add($launchCheckBox)

$progress = New-Object System.Windows.Forms.ProgressBar
$progress.Location = New-Object System.Drawing.Point(18, 250)
$progress.Size = New-Object System.Drawing.Size(604, 18)
$progress.Minimum = 0
$progress.Maximum = 100
$form.Controls.Add($progress)

$statusLabel = New-Object System.Windows.Forms.Label
$statusLabel.Text = "Ready to install."
$statusLabel.AutoSize = $true
$statusLabel.Location = New-Object System.Drawing.Point(18, 224)
$form.Controls.Add($statusLabel)

$installButton = New-Object System.Windows.Forms.Button
$installButton.Text = "Install"
$installButton.Location = New-Object System.Drawing.Point(434, 296)
$installButton.Size = New-Object System.Drawing.Size(90, 30)
$form.Controls.Add($installButton)

$cancelButton = New-Object System.Windows.Forms.Button
$cancelButton.Text = "Cancel"
$cancelButton.Location = New-Object System.Drawing.Point(532, 296)
$cancelButton.Size = New-Object System.Drawing.Size(90, 30)
$form.Controls.Add($cancelButton)

$form.AcceptButton = $installButton
$form.CancelButton = $cancelButton

function Set-InstallUiEnabled([bool]$enabled) {
    $pathTextBox.Enabled = $enabled
    $browseButton.Enabled = $enabled
    $desktopCheckBox.Enabled = $enabled
    $launchCheckBox.Enabled = $enabled
    $installButton.Enabled = $enabled
    $cancelButton.Enabled = $enabled
}

$browseButton.Add_Click({
    $dialog = New-Object System.Windows.Forms.FolderBrowserDialog
    $dialog.Description = "Select installation folder for UsageTracker"
    $dialog.SelectedPath = $pathTextBox.Text
    $dialog.ShowNewFolderButton = $true
    if ($dialog.ShowDialog() -eq [System.Windows.Forms.DialogResult]::OK) {
        $pathTextBox.Text = $dialog.SelectedPath
    }
})

$cancelButton.Add_Click({
    $form.DialogResult = [System.Windows.Forms.DialogResult]::Cancel
    $form.Close()
})

$installButton.Add_Click({
    $installDir = $pathTextBox.Text.Trim()
    if ([string]::IsNullOrWhiteSpace($installDir)) {
        [System.Windows.Forms.MessageBox]::Show(
            "Please choose an installation directory.",
            "UsageTracker Setup",
            [System.Windows.Forms.MessageBoxButtons]::OK,
            [System.Windows.Forms.MessageBoxIcon]::Warning
        ) | Out-Null
        return
    }

    try {
        Set-InstallUiEnabled $false
        $statusLabel.Text = "Preparing installation..."
        $progress.Value = 10
        [System.Windows.Forms.Application]::DoEvents()

        New-Item -ItemType Directory -Path $installDir -Force | Out-Null
        $payloadFiles = Get-ChildItem -Path $scriptDir -File | Where-Object { $_.Name -notin @("install.ps1", "install.vbs") }
        $totalFiles = [Math]::Max($payloadFiles.Count, 1)
        $copied = 0

        foreach ($file in $payloadFiles) {
            Copy-Item -Path $file.FullName -Destination (Join-Path $installDir $file.Name) -Force
            $copied++
            $progress.Value = [Math]::Min(80, [int](10 + (($copied * 70) / $totalFiles)))
            $statusLabel.Text = "Copying files ($copied/$totalFiles)..."
            [System.Windows.Forms.Application]::DoEvents()
        }

        $targetExe = Join-Path $installDir "UsageTracker.exe"
        if (-not (Test-Path $targetExe)) {
            throw "UsageTracker.exe not found after copy."
        }

        $statusLabel.Text = "Preparing uninstaller..."
        $progress.Value = 85
        [System.Windows.Forms.Application]::DoEvents()

        $uninstallerExe = Join-Path $installDir "UsageTracker.Uninstaller.exe"
        if (-not (Test-Path $uninstallerExe)) {
            throw "UsageTracker.Uninstaller.exe not found after copy."
        }

        $statusLabel.Text = "Creating shortcuts..."
        $progress.Value = 90
        [System.Windows.Forms.Application]::DoEvents()

        $wsh = New-Object -ComObject WScript.Shell
        $startMenuDir = Join-Path $env:AppData "Microsoft\Windows\Start Menu\Programs\UsageTracker"
        New-Item -ItemType Directory -Path $startMenuDir -Force | Out-Null

        $startShortcut = $wsh.CreateShortcut((Join-Path $startMenuDir "UsageTracker.lnk"))
        $startShortcut.TargetPath = $targetExe
        $startShortcut.WorkingDirectory = $installDir
        $startShortcut.IconLocation = $targetExe
        $startShortcut.Save()

        $uninstallShortcut = $wsh.CreateShortcut((Join-Path $startMenuDir "Uninstall UsageTracker.lnk"))
        $uninstallShortcut.TargetPath = $uninstallerExe
        $uninstallShortcut.Arguments = ""
        $uninstallShortcut.WorkingDirectory = $installDir
        $uninstallShortcut.IconLocation = $targetExe
        $uninstallShortcut.Save()

        $folderUninstallShortcut = $wsh.CreateShortcut((Join-Path $installDir "Uninstall UsageTracker.lnk"))
        $folderUninstallShortcut.TargetPath = $uninstallerExe
        $folderUninstallShortcut.Arguments = ""
        $folderUninstallShortcut.WorkingDirectory = $installDir
        $folderUninstallShortcut.IconLocation = $targetExe
        $folderUninstallShortcut.Save()

        if ($desktopCheckBox.Checked) {
            $desktopPath = [Environment]::GetFolderPath("DesktopDirectory")
            $desktopShortcut = $wsh.CreateShortcut((Join-Path $desktopPath "UsageTracker.lnk"))
            $desktopShortcut.TargetPath = $targetExe
            $desktopShortcut.WorkingDirectory = $installDir
            $desktopShortcut.IconLocation = $targetExe
            $desktopShortcut.Save()
        }

        $uninstallCommand = "`"$uninstallerExe`""
        $uninstallRegPath = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\UsageTracker"
        New-Item -Path $uninstallRegPath -Force | Out-Null
        Set-ItemProperty -Path $uninstallRegPath -Name "DisplayName" -Value "UsageTracker"
        Set-ItemProperty -Path $uninstallRegPath -Name "DisplayVersion" -Value "1.0.0"
        Set-ItemProperty -Path $uninstallRegPath -Name "Publisher" -Value "UsageTracker"
        Set-ItemProperty -Path $uninstallRegPath -Name "InstallLocation" -Value $installDir
        Set-ItemProperty -Path $uninstallRegPath -Name "DisplayIcon" -Value "$targetExe,0"
        Set-ItemProperty -Path $uninstallRegPath -Name "UninstallString" -Value $uninstallCommand
        Set-ItemProperty -Path $uninstallRegPath -Name "QuietUninstallString" -Value $uninstallCommand
        New-ItemProperty -Path $uninstallRegPath -Name "NoModify" -Value 1 -PropertyType DWord -Force | Out-Null
        New-ItemProperty -Path $uninstallRegPath -Name "NoRepair" -Value 1 -PropertyType DWord -Force | Out-Null

        $statusLabel.Text = "Finishing..."
        $progress.Value = 100
        [System.Windows.Forms.Application]::DoEvents()

        if ($launchCheckBox.Checked) {
            Start-Process -FilePath $targetExe
        }

        [System.Windows.Forms.MessageBox]::Show(
            "Installation completed successfully.",
            "UsageTracker Setup",
            [System.Windows.Forms.MessageBoxButtons]::OK,
            [System.Windows.Forms.MessageBoxIcon]::Information
        ) | Out-Null

        $form.DialogResult = [System.Windows.Forms.DialogResult]::OK
        $form.Close()
    }
    catch {
        $statusLabel.Text = "Installation failed."
        $progress.Value = 0
        Set-InstallUiEnabled $true
        [System.Windows.Forms.MessageBox]::Show(
            "Install failed: $($_.Exception.Message)",
            "UsageTracker Setup",
            [System.Windows.Forms.MessageBoxButtons]::OK,
            [System.Windows.Forms.MessageBoxIcon]::Error
        ) | Out-Null
    }
})

$result = $form.ShowDialog()
if ($result -eq [System.Windows.Forms.DialogResult]::OK) {
    exit 0
}

exit 1
'@
Set-Content -Path $installPs1Path -Value $installPs1 -Encoding Ascii

$installVbsPath = Join-Path $stagePath "install.vbs"
$installVbs = @'
Dim shell, command, code
Set shell = CreateObject("WScript.Shell")
command = "powershell -NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File """ & Replace(WScript.ScriptFullName, "install.vbs", "install.ps1") & """"
code = shell.Run(command, 0, True)
WScript.Quit code
'@
Set-Content -Path $installVbsPath -Value $installVbs -Encoding Ascii

$installerFiles = @("install.vbs", "install.ps1") + ($payloadFiles | ForEach-Object { $_.Name })

$stringLines = New-Object System.Collections.Generic.List[string]
$sourceLines = New-Object System.Collections.Generic.List[string]
for ($index = 0; $index -lt $installerFiles.Count; $index++) {
    $token = "FILE$index"
    $name = $installerFiles[$index]
    $stringLines.Add("$token=$name")
    $sourceLines.Add("%$token%=")
}

$stringLines.Insert(0, "UserQuietInstCmd=wscript.exe //B //Nologo install.vbs")
$stringLines.Insert(0, "AdminQuietInstCmd=wscript.exe //B //Nologo install.vbs")
$stringLines.Insert(0, "PostInstallCmd=<None>")
$stringLines.Insert(0, "AppLaunched=wscript.exe //B //Nologo install.vbs")
$stringLines.Insert(0, "FriendlyName=UsageTracker Setup")
$stringLines.Insert(0, "TargetName=$tempSetupPath")
$stringLines.Insert(0, "FinishMessage=Installation completed.")
$stringLines.Insert(0, "DisplayLicense=")
$stringLines.Insert(0, "InstallPrompt=")

$sedContent = @"
[Version]
Class=IEXPRESS
SEDVersion=3
[Options]
PackagePurpose=InstallApp
ShowInstallProgramWindow=0
HideExtractAnimation=1
UseLongFileName=1
InsideCompressed=1
CAB_FixedSize=0
CAB_ResvCodeSigning=0
RebootMode=N
InstallPrompt=%InstallPrompt%
DisplayLicense=%DisplayLicense%
FinishMessage=%FinishMessage%
TargetName=%TargetName%
FriendlyName=%FriendlyName%
AppLaunched=%AppLaunched%
PostInstallCmd=%PostInstallCmd%
AdminQuietInstCmd=%AdminQuietInstCmd%
UserQuietInstCmd=%UserQuietInstCmd%
SourceFiles=SourceFiles

[Strings]
$($stringLines -join [Environment]::NewLine)

[SourceFiles]
SourceFiles0=$stagePath\

[SourceFiles0]
$($sourceLines -join [Environment]::NewLine)
"@

Set-Content -Path $sedPath -Value $sedContent -Encoding Ascii

$iexpressPath = Join-Path $env:SystemRoot "System32\iexpress.exe"
if (-not (Test-Path $iexpressPath)) {
    throw "IExpress not found at: $iexpressPath"
}

& $iexpressPath /N $sedPath | Out-Null

if (-not (Test-Path $tempSetupPath)) {
    throw "Failed to create setup: $tempSetupPath"
}

Copy-Item -Path $tempSetupPath -Destination $setupPath -Force

if (-not (Test-Path $setupPath)) {
    throw "Failed to create setup: $setupPath"
}

Write-Host "Setup created: $setupPath"
