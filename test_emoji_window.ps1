# Used by test_emoji.sh: keeps the test's window off the screen, then (-Type) sends it letters and emoji as Windows does:
# "hi ", a party popper, a heart, " yo".
param([switch]$Type)
Add-Type @"
using System;using System.Runtime.InteropServices;
public class W{
[DllImport("user32.dll",CharSet=CharSet.Unicode)]public static extern bool PostMessageW(IntPtr h,uint m,IntPtr w,IntPtr l);
[DllImport("user32.dll")]public static extern bool SetWindowPos(IntPtr h,IntPtr a,int x,int y,int w,int t,uint f);
}
"@
$h=[IntPtr]::Zero
for($i=0;$i -lt 200 -and $h -eq [IntPtr]::Zero;$i++){
  $p=Get-CimInstance Win32_Process -Filter "Name='Together.exe'" | Where-Object { $_.CommandLine -match 'emojiwin' } | Select-Object -First 1
  if($p){ $g=Get-Process -Id $p.ProcessId -ErrorAction SilentlyContinue; if($g){ $h=$g.MainWindowHandle } }
  if($h -eq [IntPtr]::Zero){ Start-Sleep -Milliseconds 50 }
}
if($h -eq [IntPtr]::Zero){ 'no window'; exit 1 }
if(-not $Type){ for($i=0;$i -lt 40;$i++){ [void][W]::SetWindowPos($h,[IntPtr]1,-6000,-6000,0,0,0x11); Start-Sleep -Milliseconds 100 }; exit 0 }
foreach($c in 0x68,0x69,0x20,0xD83C,0xDF89,0x2764,0xFE0F,0x20,0x79,0x6F){ [void][W]::PostMessageW($h,0x102,[IntPtr]$c,[IntPtr]1); Start-Sleep -Milliseconds 150 }
