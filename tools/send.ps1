# Remote Script'e elle komut gönderir (test için). Live açık ve Control Surface olarak BangerWheel seçili olmalı.
#   .\send.ps1 ping
#   .\send.ps1 children audio_effects
#   .\send.ps1 load audio_effects "EQ Eight"
#   .\send.ps1 index
param([Parameter(Mandatory = $true, Position = 0)][string]$Cmd,
      [Parameter(Position = 1, ValueFromRemainingArguments = $true)][string[]]$Path = @())
$udp = New-Object System.Net.Sockets.UdpClient
$udp.Client.ReceiveTimeout = 20000
$json = @{ id = 1; cmd = $Cmd; path = @($Path) } | ConvertTo-Json -Compress
$bytes = [Text.Encoding]::UTF8.GetBytes($json)
[void]$udp.Send($bytes, $bytes.Length, '127.0.0.1', 47011)
$from = New-Object System.Net.IPEndPoint ([System.Net.IPAddress]::Any, 0)
try { [Text.Encoding]::UTF8.GetString($udp.Receive([ref]$from)) }
catch { 'Cevap yok: Live acik mi, Control Surface olarak BangerWheel secili mi?' }
finally { $udp.Close() }
