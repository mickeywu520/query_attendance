using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace query_attendance
{
    public class AttendanceService : IDisposable
    {
        private readonly HttpClient _httpClient;
        private readonly string _baseUrl;
        private readonly string _loginUrl;
        private readonly string _deptUrl;
        private readonly string _attendanceUrl;
        private readonly string _companyNo;
        private readonly string _companyId;

        private static readonly Dictionary<string, string> BaseHeaders = new Dictionary<string, string>
        {
            ["User-Agent"] = "Mozilla/5.0 (Linux; Android 6.0; Nexus 5 Build/MRA58N) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/148.0.0.0 Mobile Safari/537.36",
            ["Accept"] = "text/html,application/xhtml+xml,application/xml;q=0.9,image/avif,image/webp,image/apng,*/*;q=0.8,application/signed-exchange;v=b3;q=0.7",
            ["Accept-Language"] = "zh-TW,zh;q=0.9,en-US;q=0.8,en;q=0.7,zh-CN;q=0.6,ja;q=0.5",
            ["Accept-Encoding"] = "gzip, deflate",
            ["Connection"] = "keep-alive",
            ["Upgrade-Insecure-Requests"] = "1",
            ["Cache-Control"] = "max-age=0",
        };

        public AttendanceService(string baseUrl, string companyNo, string companyId)
        {
            _baseUrl = baseUrl.TrimEnd('/');
            _loginUrl = $"{_baseUrl}/loginFOpen.asp";
            _deptUrl = $"{_baseUrl}/DEPT/";
            _attendanceUrl = $"{_baseUrl}/DEPT/Personal_Atten_ErrorList.asp";
            _companyNo = companyNo;
            _companyId = companyId;

            var cookieContainer = new CookieContainer();
            var handler = new HttpClientHandler
            {
                CookieContainer = cookieContainer,
                AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate,
            };
            _httpClient = new HttpClient(handler)
            {
                Timeout = TimeSpan.FromSeconds(15),
            };
        }

        private HttpRequestMessage CreateRequest(HttpMethod method, string url, string referer = null)
        {
            var request = new HttpRequestMessage(method, url);
            foreach (var kv in BaseHeaders)
            {
                if (kv.Key == "Accept-Encoding" || kv.Key == "Connection" || kv.Key == "Cache-Control")
                    continue;
                request.Headers.TryAddWithoutValidation(kv.Key, kv.Value);
            }
            if (!string.IsNullOrEmpty(referer))
                request.Headers.TryAddWithoutValidation("Referer", referer);
            return request;
        }

        private async Task<string> GetStringAsync(string url, string referer = null)
        {
            using (var request = CreateRequest(HttpMethod.Get, url, referer))
            using (var response = await _httpClient.SendAsync(request))
            {
                return await response.Content.ReadAsStringAsync();
            }
        }

        public async Task<AttendanceResult> QueryTodayClockInAsync(string username, string password)
        {
            try
            {
                // 1. Initialize session
                await GetStringAsync(_loginUrl);
                await GetStringAsync(_loginUrl);

                // 2. Login
                var loginResponseText = await LoginAsync(username, password);
                if (loginResponseText == null)
                {
                    return new AttendanceResult { Success = false, ErrorMessage = "登入失敗 - 請檢查帳號密碼" };
                }

                // 3. Follow login redirect
                var redirectUrl = ExtractRedirectUrl(loginResponseText);
                if (!string.IsNullOrEmpty(redirectUrl))
                {
                    await GetStringAsync(redirectUrl, _loginUrl);
                }

                // 4. Bridge DEPT session
                await BridgeDeptSessionAsync();

                // 5. Query attendance
                var today = DateTime.Now;
                var yearMonth = $"{today.Year}/{today.Month}";
                var todayStr = $"{today.Year}/{today.Month:D2}/{today.Day:D2}";

                var allHtml = await QueryAllPagesAsync(yearMonth);

                if (allHtml.Count == 0)
                {
                    return new AttendanceResult { Success = false, ErrorMessage = "無法取得考勤資料" };
                }

                // 6. Parse for today's clock-in
                var clockIn = ParseTodayClockIn(allHtml, todayStr);
                if (clockIn == null)
                {
                    return new AttendanceResult { Success = false, ErrorMessage = $"找不到 {todayStr} 的上班打卡記錄" };
                }

                return new AttendanceResult
                {
                    Success = true,
                    ClockInTime = clockIn,
                };
            }
            catch (TaskCanceledException)
            {
                return new AttendanceResult { Success = false, ErrorMessage = "連線逾時，請檢查網路" };
            }
            catch (HttpRequestException ex)
            {
                return new AttendanceResult { Success = false, ErrorMessage = $"網路錯誤: {ex.Message}" };
            }
            catch (Exception ex)
            {
                return new AttendanceResult { Success = false, ErrorMessage = $"錯誤: {ex.Message}" };
            }
        }

        private async Task<string> LoginAsync(string username, string password)
        {
            var payload = new FormUrlEncodedContent(new[]
            {
                new KeyValuePair<string, string>("op", "act"),
                new KeyValuePair<string, string>("hidIsCheckOTP", "0"),
                new KeyValuePair<string, string>("companyno", _companyNo),
                new KeyValuePair<string, string>("companyid", _companyId),
                new KeyValuePair<string, string>("username", username),
                new KeyValuePair<string, string>("password", password),
                new KeyValuePair<string, string>("Mangoket_OTP", ""),
                new KeyValuePair<string, string>("selLanguage", "0"),
                new KeyValuePair<string, string>("imageField.x", "0"),
                new KeyValuePair<string, string>("imageField.y", "0"),
                new KeyValuePair<string, string>("string1", "瀏覽器請使用Chrome"),
            });

            using (var request = CreateRequest(HttpMethod.Post, _loginUrl, _loginUrl))
            {
                request.Content = payload;
                using (var response = await _httpClient.SendAsync(request))
                {
                    var text = await response.Content.ReadAsStringAsync();

                    bool hasLoginFail = text.Contains("使用者認證失敗") || text.Contains("無法登入");
                    bool hasRedirect = !string.IsNullOrEmpty(ExtractRedirectUrl(text));

                    if (hasLoginFail || !hasRedirect)
                        return null;

                    return text;
                }
            }
        }

        private string ExtractRedirectUrl(string html)
        {
            if (string.IsNullOrEmpty(html)) return null;
            var match = Regex.Match(html,
                @"location\.(?:replace|href)\s*[=\(]\s*[""']([^""']+)[""']",
                RegexOptions.IgnoreCase);
            if (match.Success)
            {
                var url = match.Groups[1].Value;
                if (url.StartsWith("/"))
                    url = $"{_baseUrl.Replace("/ehrportal", "")}{url}";
                else if (!url.StartsWith("http"))
                    url = $"{_baseUrl}/{url}";
                return url;
            }
            return null;
        }

        private async Task BridgeDeptSessionAsync()
        {
            using (var request = CreateRequest(HttpMethod.Get, _deptUrl, _loginUrl))
            using (var response = await _httpClient.SendAsync(request))
            {
                // DEPT root may return 403, that's OK
            }

            var errorUrl = $"{_baseUrl}/DEPT/Personal_Atten_Error.asp";
            await GetStringAsync(errorUrl, _deptUrl);
        }

        private async Task<List<string>> QueryAllPagesAsync(string yearMonth)
        {
            var allHtml = new List<string>();
            int page = 1;
            int? totalPages = null;

            while (true)
            {
                var url = $"{_attendanceUrl}?YM1={yearMonth}&YM2={yearMonth}&DataType=1&DataCode=&order=WorkDate&ordertype=1&page={page}";
                var refererUrl = $"{_baseUrl}/DEPT/Personal_Atten_Error.asp";

                using (var request = CreateRequest(HttpMethod.Get, url, refererUrl))
                using (var response = await _httpClient.SendAsync(request))
                {
                    if (!response.IsSuccessStatusCode)
                        break;

                    var html = await response.Content.ReadAsStringAsync();
                    allHtml.Add(html);

                    // Parse total pages from first response
                    if (page == 1 && totalPages == null)
                    {
                        var selMatch = Regex.Match(html,
                            @"<select[^>]*name=[""']selPage[""'][^>]*>.*?</select>",
                            RegexOptions.Singleline | RegexOptions.IgnoreCase);
                        if (selMatch.Success)
                        {
                            var pageMatches = Regex.Matches(selMatch.Value, @"page=(\d+)");
                            if (pageMatches.Count > 0)
                                totalPages = pageMatches.Cast<Match>().Max(m => int.Parse(m.Groups[1].Value));
                        }
                        totalPages = totalPages ?? 1;
                    }

                    if (totalPages.HasValue && page >= totalPages.Value)
                        break;

                    page++;
                    await Task.Delay(500);
                }
            }

            return allHtml;
        }

        private string ParseTodayClockIn(List<string> allHtml, string todayDateStr)
        {
            foreach (var html in allHtml)
            {
                var trMatches = Regex.Matches(html, @"<tr[^>]*>.*?</tr>", RegexOptions.Singleline | RegexOptions.IgnoreCase);

                foreach (Match trMatch in trMatches)
                {
                    var tr = trMatch.Value;

                    var datePattern = $"{Regex.Escape(todayDateStr)} \\d{{2}}:\\d{{2}}";
                    if (!Regex.IsMatch(tr, datePattern))
                        continue;

                    var tdMatches = Regex.Matches(tr, @"<td[^>]*>(.*?)</td>", RegexOptions.Singleline | RegexOptions.IgnoreCase);
                    var tds = tdMatches.Cast<Match>().Select(m => m.Groups[1].Value.Trim()).ToArray();

                    if (tds.Length < 2)
                        continue;

                    var cardType = tds.Length > 2 ? StripHtml(tds[2]) : "";
                    var actual = StripHtml(tds[1]);
                    var scheduled = StripHtml(tds[0]);

                    if (!actual.Contains(":") || !scheduled.Contains(":"))
                        continue;

                    // Return the first "上班" (clock-in) actual time
                    if (cardType.Contains("上班") || cardType.Contains("上"))
                    {
                        var timeMatch = Regex.Match(actual, @"\d{2}:\d{2}");
                        return timeMatch.Success ? timeMatch.Value : actual;
                    }
                }
            }

            return null;
        }

        private static string StripHtml(string input)
        {
            if (string.IsNullOrEmpty(input)) return "";
            return Regex.Replace(input, @"<[^>]+>", "").Trim();
        }

        public void Dispose()
        {
            _httpClient?.Dispose();
        }
    }
}
