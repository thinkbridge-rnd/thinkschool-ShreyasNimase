param(
    [Parameter(Mandatory)][string]$BaseUrl,
    [int]$Iterations = 40
)

$BaseUrl = $BaseUrl.TrimEnd('/')
$calls = @(
    @{ Method = 'GET';  Path = '/health' }
    @{ Method = 'GET';  Path = '/api/quotes' }
    @{ Method = 'POST'; Path = '/api/quotes'; Body = '{"text":"x","author":"y"}' }  # no token: expect 401
    @{ Method = 'GET';  Path = '/api/does-not-exist' }
    @{ Method = 'GET';  Path = '/nope' }
)

for ($i = 1; $i -le $Iterations; $i++) {
    foreach ($c in $calls) {
        $params = @{ Uri = "$BaseUrl$($c.Path)"; Method = $c.Method; UseBasicParsing = $true }
        if ($c.Body) { $params.Body = $c.Body; $params.ContentType = 'application/json' }
        try {
            $status = (Invoke-WebRequest @params).StatusCode
        } catch {
            # 4xx/5xx throw in Windows PowerShell; record the code and keep going
            $status = [int]$_.Exception.Response.StatusCode
        }
        Write-Host ("{0,2} {1,-4} {2,-22} {3}" -f $i, $c.Method, $c.Path, $status)
    }
    Start-Sleep -Milliseconds 250
}
