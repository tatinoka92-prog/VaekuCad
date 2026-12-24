# Serveri MCP i rremë i Revit-it për provën: i njëjti mjet (revit_send_code_to_revit) dhe e njëjta thirrje; "Revit-i" kopjon një vk_cad.json gati.
param([string]$Json)
$utf8 = New-Object Text.UTF8Encoding $false
$hyrja = New-Object IO.StreamReader([Console]::OpenStandardInput(), $utf8); $dalja = New-Object IO.StreamWriter([Console]::OpenStandardOutput(), $utf8); $dalja.AutoFlush = $true
function Thuaj($id, $r) { $dalja.WriteLine((@{ jsonrpc = '2.0'; id = $id; result = $r } | ConvertTo-Json -Depth 12 -Compress)) }
while ($null -ne ($l = $hyrja.ReadLine())) {
  if (-not $l.Trim()) { continue }; $m = $l | ConvertFrom-Json
  switch ($m.method) {
    'initialize' { Thuaj $m.id @{ protocolVersion = $m.params.protocolVersion; capabilities = @{ tools = @{} }; serverInfo = @{ name = 'rvt-mcp (prova)'; version = '1.0' } } }
    'tools/list' { Thuaj $m.id @{ tools = @(@{ name = 'revit_send_code_to_revit'; description = 'C#'; inputSchema = @{ type = 'object'; properties = @{ code = @{ type = 'string' }; modules = @{ type = 'array' }; usage_context = @{ type = 'string'; enum = @('test', 'project') } }; required = @('code', 'usage_context') } }) } }
    'tools/call' {
      $k = [string]$m.params.arguments.code
      if ($k -match 'VkLoad\.Check\("vk_cadexport"\)' -and $k -match 'app, @"([^"]+)"' -and $m.params.arguments.modules -contains 'vk_loader') {
        $x = [IO.File]::ReadAllText($Json, $utf8); $i = $x.IndexOf('"info"'); $i = $x.IndexOf('{', $i) + 1
        [IO.File]::WriteAllText($Matches[1], $x.Insert($i, '"doc":"PROVA REVIT",'), $utf8); Thuaj $m.id @{ content = @(@{ type = 'text'; text = "OK u eksportua: $($Matches[1])" }) }
      } else { Thuaj $m.id @{ isError = $true; content = @(@{ type = 'text'; text = "thirrje e papritur: $k" }) } }
    }
  }
}
