Unicode true
Target amd64-unicode
ManifestDPIAware true
RequestExecutionLevel admin
SetCompressor /SOLID lzma
SetCompressorDictSize 16
!include "MUI2.nsh"
!include "nsDialogs.nsh"
!include "LogicLib.nsh"
!include "WinVer.nsh"
!ifndef PAYLOAD
!define PAYLOAD "..\..\artifacts"
!endif
!ifndef OUTPUT
!define OUTPUT "..\..\ClassroomGuard-1.3.0-alpha.0-Setup.exe"
!endif
Name "ClassroomGuard 1.3.0-alpha.0"
Caption "ClassroomGuard 1.3.0-alpha.0   ·   Muhammadiev Jahongirxon"
OutFile "${OUTPUT}"
InstallDir "$PROGRAMFILES64\ClassroomGuard Teacher"
BrandingText "Muhammadiev Jahongirxon"
VIProductVersion "1.3.0.0"
VIAddVersionKey "ProductName" "ClassroomGuard"
VIAddVersionKey "FileDescription" "ClassroomGuard 1.3.0-alpha.0 · Windows x64 setup"
VIAddVersionKey "FileVersion" "1.3.0-alpha.0"
VIAddVersionKey "ProductVersion" "1.3.0-alpha.0"
VIAddVersionKey "CompanyName" "Muhammadiev Jahongirxon"
VIAddVersionKey "LegalCopyright" "Muhammadiev Jahongirxon"
!define MUI_ICON "..\..\assets\app.ico"
!define MUI_UNICON "..\..\assets\app.ico"
!define MUI_ABORTWARNING
!define MUI_WELCOMEPAGE_TITLE "ClassroomGuard 1.3.0-alpha.0"
!define MUI_WELCOMEPAGE_TEXT "O‘qituvchi yoki o‘quvchi dasturini shu kompyuterga o‘rnating.$\r$\n$\r$\nAvval o‘qituvchi kompyuterini sozlang. O‘quvchi uchun classroom.key fayli va oddiy Windows hisobi kerak.$\r$\n$\r$\nYangilashdan avval ClassroomGuard oynalarini yoping va o‘quvchi hisobidan chiqing. Microsoft Edge WebView2 Runtime kerak."
!insertmacro MUI_PAGE_WELCOME
Var Teacher
Var Pupil
Var Role
Var Stage
Var Summary
Var TeacherNet
Var Rule
Page custom RolePage RoleLeave
!insertmacro MUI_PAGE_INSTFILES
!define MUI_FINISHPAGE_TITLE "ClassroomGuard o‘rnatildi"
!define MUI_FINISHPAGE_TEXT "$Summary"
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "Uzbek"

Function .onInit
 SetRegView 64
 SetShellVarContext all
 StrCpy $INSTDIR "$PROGRAMFILES64\ClassroomGuard Teacher"
 StrCpy $Role ""
 StrCpy $Rule 0
 ${If} ${Silent}
  SetErrorLevel 2
  Abort
 ${EndIf}
 ${IfNot} ${AtLeastWin10}
  MessageBox MB_ICONSTOP "Windows 10 yoki Windows 11 x64 kerak."
  Abort
 ${EndIf}
FunctionEnd

Function RolePage
 !insertmacro MUI_HEADER_TEXT "Kompyuter vazifasi" "Faqat tanlangan dastur o‘rnatiladi."
 nsDialogs::Create 1018
 Pop $0
 ${If} $0 == error
  Abort
 ${EndIf}
 ${NSD_CreateRadioButton} 0 1u 100% 14u "O‘qituvchi   /   Admin"
 Pop $Teacher
 ${NSD_CreateLabel} 12u 18u 94% 24u "Sinfni boshqarish, testlar yaratish va natijalarni PDF sifatida saqlash. Ish stoliga yorliq qo‘shiladi."
 Pop $0
 ${NSD_CreateCheckbox} 12u 43u 94% 20u "Mahalliy tarmoqda qurilmalarni topishga ruxsat berish (UDP 8788, Private/Domain)"
 Pop $TeacherNet
 ${NSD_CreateRadioButton} 0 74u 100% 14u "O‘quvchi   /   Student"
 Pop $Pupil
 ${NSD_CreateLabel} 12u 91u 94% 42u "Agent xizmati, kirishda ochiladigan o‘quvchi paneli va mahalliy tarmoq qoidasi o‘rnatiladi. Keyingi oynada hisob va sinf kalitini tanlang. O‘qituvchi belgilagan cheklovlar amal qiladi."
 Pop $0
 ${NSD_OnClick} $Teacher ToggleRule
 ${NSD_OnClick} $Pupil ToggleRule
 ${If} $Role == "teacher"
  ${NSD_Check} $Teacher
 ${ElseIf} $Role == "student"
  ${NSD_Check} $Pupil
 ${EndIf}
 ${NSD_SetState} $TeacherNet $Rule
 Call UpdateRule
 nsDialogs::Show
FunctionEnd
Function ToggleRule
 Pop $0
 Call UpdateRule
FunctionEnd
Function UpdateRule
 ${NSD_GetState} $Teacher $0
 EnableWindow $TeacherNet $0
FunctionEnd
Function RoleLeave
 ${NSD_GetState} $Teacher $0
 ${NSD_GetState} $Pupil $1
 ${NSD_GetState} $TeacherNet $Rule
 ${If} $0 == ${BST_CHECKED}
  StrCpy $Role "teacher"
 ${ElseIf} $1 == ${BST_CHECKED}
  StrCpy $Role "student"
 ${Else}
  MessageBox MB_ICONINFORMATION "Kompyuter vazifasini tanlang."
  Abort
 ${EndIf}
FunctionEnd

Section "ClassroomGuard"
 SetShellVarContext all
 SetRegView 64
 ${If} $Role == "teacher"
  SetOutPath "$INSTDIR\Admin"
  File /r /x "*.pdb" "${PAYLOAD}\Admin\*"
  SetOutPath "$INSTDIR"
  File "..\..\docs\legacy-1.2\BOSHLASH.md"
  File "..\..\scripts\install-admin-firewall.ps1"
  WriteUninstaller "$INSTDIR\Uninstall.exe"
  CreateShortcut "$DESKTOP\ClassroomGuard Admin.lnk" "$INSTDIR\Admin\ClassroomGuard.Admin.exe"
  CreateShortcut "$SMPROGRAMS\ClassroomGuard Admin.lnk" "$INSTDIR\Admin\ClassroomGuard.Admin.exe"
  WriteRegStr HKLM "Software\Microsoft\Windows\CurrentVersion\Uninstall\ClassroomGuardTeacher" "DisplayName" "ClassroomGuard Admin"
  WriteRegStr HKLM "Software\Microsoft\Windows\CurrentVersion\Uninstall\ClassroomGuardTeacher" "Publisher" "Muhammadiev Jahongirxon"
  WriteRegStr HKLM "Software\Microsoft\Windows\CurrentVersion\Uninstall\ClassroomGuardTeacher" "DisplayVersion" "1.3.0-alpha.0"
  WriteRegStr HKLM "Software\Microsoft\Windows\CurrentVersion\Uninstall\ClassroomGuardTeacher" "UninstallString" '"$INSTDIR\Uninstall.exe"'
  WriteRegStr HKLM "Software\Microsoft\Windows\CurrentVersion\Uninstall\ClassroomGuardTeacher" "DisplayIcon" "$INSTDIR\Admin\ClassroomGuard.Admin.exe"
  StrCpy $Summary "Ish stolidan ClassroomGuard Admin dasturini oching. Sozlamalarda sinf kalitini yarating yoki mavjud kalitni yuklang. O‘quvchi kompyuterida shu o‘rnatuvchini qayta ochib, O‘quvchi bo‘limini tanlang."
  ${If} $Rule == ${BST_CHECKED}
   StrCpy $0 1
   ExecWait '"$SYSDIR\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -ExecutionPolicy RemoteSigned -File "$INSTDIR\install-admin-firewall.ps1"' $0
   ${If} $0 != 0
    MessageBox MB_ICONEXCLAMATION "Admin o‘rnatildi. Tarmoq qoidasini qo‘shib bo‘lmadi. Administrator bilan UDP 8788 portini tekshiring."
   ${EndIf}
  ${EndIf}
 ${ElseIf} $Role == "student"
  System::Call 'kernel32::GetCurrentProcessId() i .r0'
  StrCpy $Stage "$PROGRAMFILES64\ClassroomGuard-Setup-$0"
  IfFileExists "$Stage\*.*" 0 +3
  MessageBox MB_ICONSTOP "Vaqtinchalik papka band. Qayta urinib ko‘ring."
  Abort
  SetOutPath "$Stage\artifacts\Agent"
  File /r /x "*.pdb" "${PAYLOAD}\Agent\*"
  SetOutPath "$Stage\artifacts\StudentShell"
  File /r /x "*.pdb" "${PAYLOAD}\StudentShell\*"
  SetOutPath "$Stage\artifacts\Ctl"
  File /r /x "*.pdb" "${PAYLOAD}\Ctl\*"
  SetOutPath "$Stage\scripts"
  File "..\..\scripts\install.ps1"
  File "..\..\scripts\uninstall.ps1"
  File "..\..\scripts\emergency-password.ps1"
  File "..\..\scripts\emergency-uninstall.ps1"
  File "StudentWizard.ps1"
  StrCpy $0 1
  ExecWait '"$SYSDIR\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -STA -ExecutionPolicy RemoteSigned -File "$Stage\scripts\StudentWizard.ps1"' $0
  SetOutPath "$PROGRAMFILES64"
  RMDir /r "$Stage"
  ${If} $0 != 0
   ${If} $0 == 2
    MessageBox MB_ICONINFORMATION "O‘rnatish bekor qilindi."
   ${Else}
    MessageBox MB_ICONSTOP "O‘rnatish tugamadi. Hisob, sinf kaliti va Windows PowerShell sozlamalarini tekshiring."
   ${EndIf}
   SetErrorLevel 1
   Abort
  ${EndIf}
  StrCpy $Summary "O‘quvchi hisobiga qayta kiring. O‘qituvchi kompyuterida Sozlamalar orqali device-enrollment.json faylini yuklang. Test yuborishdan oldin Sinf sahifasidagi ulanish holatini tekshiring."
 ${Else}
  Abort
 ${EndIf}
SectionEnd

Section "Uninstall"
 SetShellVarContext all
 SetRegView 64
 StrCpy $INSTDIR "$PROGRAMFILES64\ClassroomGuard Teacher"
 Delete "$DESKTOP\ClassroomGuard Admin.lnk"
 Delete "$SMPROGRAMS\ClassroomGuard Admin.lnk"
 Delete "$INSTDIR\BOSHLASH.md"
 Delete "$INSTDIR\install-admin-firewall.ps1"
 RMDir /r "$INSTDIR\Admin"
 Delete "$INSTDIR\Uninstall.exe"
 RMDir "$INSTDIR"
 DeleteRegKey HKLM "Software\Microsoft\Windows\CurrentVersion\Uninstall\ClassroomGuardTeacher"
SectionEnd
