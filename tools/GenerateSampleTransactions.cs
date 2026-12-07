#:property PublishAot=false
#:property JsonSerializerIsReflectionEnabledByDefault=true

// Generates a deterministic, fictional two-account household in Akahu's transaction format.
// Run from the repo root: dotnet run tools/GenerateSampleTransactions.cs
// An optional argument overrides the output path (default: ./sample-transactions.json).
// Includes salary, bills, everyday purchases, transfers, recurring repayments,
// missing merchant enrichment, and a running balance for the transaction account.

using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

const string MainAccount = "acc_sample_main_0000000000001";
const string VisaAccount = "acc_sample_visa_0000000000002";
const string UserId = "user_sample_00000000000000001";
const string ConnectionId = "conn_sample_00000000000000001";
const string VisaSuffix = "1234";

var outputPath = args.Length > 0
    ? Path.GetFullPath(args[0])
    : Path.Combine(Directory.GetCurrentDirectory(), "sample-transactions.json");

var nz = TimeZoneInfo.FindSystemTimeZoneById("Pacific/Auckland");
var first = new DateOnly(2025, 1, 1);
var last = new DateOnly(2025, 9, 16);
var rng = new Random(20250318);
var rows = new List<Row>();
var sequence = 0;

// ---- catalogue -------------------------------------------------------------------------

Merchant M(string name, string? website = null) => new("merchant_sample_" + Slug(name), name, website, null);
Category C(string name, string group) => new("nzfcc_sample_" + Slug(name), name, new Groups(new Group("group_sample_" + Slug(group), group)));

var lending = C("Lending services", "Professional Services");
var groceries = C("Groceries", "Food");
var fuel = C("Fuel", "Transport");
var eatingOut = C("Restaurants and cafes", "Food");
var streaming = C("Media and entertainment streaming", "Lifestyle");
var insurance = C("Insurance", "Professional Services");
var utilities = C("Utilities", "Household");
var telco = C("Telecommunication services", "Household");
var healthcare = C("Healthcare", "Health");
var pharmacy = C("Pharmacies", "Health");
var fitness = C("Fitness", "Health");
var bankFees = C("Banking fees", "Professional Services");
var homeImprovement = C("Home improvement", "Household");
var airTravel = C("Air travel", "Travel");
var parking = C("Parking", "Transport");
var retail = C("General retail", "Shopping");

// ---- helpers ---------------------------------------------------------------------------

void Add(string account, DateOnly date, string description, decimal amount, string type,
    Merchant? merchant = null, Category? category = null, TimeOnly? localTime = null)
{
    var id = $"trans_sample_{++sequence:D12}";
    var local = date.ToDateTime(localTime ?? TimeOnly.MinValue, DateTimeKind.Unspecified);
    var utc = TimeZoneInfo.ConvertTimeToUtc(local, nz);
    rows.Add(new Row
    {
        Id = id,
        Account = account,
        User = UserId,
        Connection = ConnectionId,
        CreatedAt = utc.AddHours(16),
        UpdatedAt = utc.AddHours(16),
        Date = utc,
        Description = description,
        Amount = decimal.Round(amount, 2),
        Type = type,
        Hash = $"{account}-{Md5(id)}",
        Meta = new Meta(account == VisaAccount ? VisaSuffix : null, merchant is null ? null : $"https://cdn.example.test/logos/{merchant.Id}"),
        Merchant = merchant,
        Category = category,
    });
}

TimeOnly CardTime() => new(rng.Next(8, 21), rng.Next(0, 60), rng.Next(0, 60));
decimal Between(decimal min, decimal max) => decimal.Round(min + (decimal)rng.NextDouble() * (max - min), 2);

IEnumerable<DateOnly> Every(int days, DateOnly start)
{
    for (var d = start; d <= last; d = d.AddDays(days)) yield return d;
}

IEnumerable<DateOnly> Monthly(int day, int fromMonth = 1, int toMonth = 9)
{
    for (var m = fromMonth; m <= toMonth; m++)
    {
        var d = new DateOnly(2025, m, Math.Min(day, DateTime.DaysInMonth(2025, m)));
        if (d >= first && d <= last) yield return d;
    }
}

// ---- MAIN ACCOUNT: income --------------------------------------------------------------

var employer = M("Acme Software", "https://acme.example.test");
foreach (var d in Monthly(20, toMonth: 8))
{
    var amount = d.Month switch { <= 3 => 6200.00m, 4 => 6425.00m, _ => 6350.00m };
    Add(MainAccount, d, "Acme Software Ltd Salary", amount, "DIRECT CREDIT", employer);
}
Add(MainAccount, new DateOnly(2025, 4, 1), "Acme Software Ltd Bonus", 1450.00m, "DIRECT CREDIT", employer);

// ---- MAIN ACCOUNT: contractual ---------------------------------------------------------

foreach (var d in Every(14, new DateOnly(2025, 1, 2)))
{
    Add(MainAccount, d, "To: Demo Home Loan A", -650.00m, "TRANSFER");
    Add(MainAccount, d, "To: Demo Home Loan B", -460.00m, "TRANSFER");
    Add(MainAccount, d, "To: Demo Home Loan C", -8.50m, "TRANSFER");
}

var carFinance = M("Demo Motor Finance", "https://kiwiautofinance.example.test");
foreach (var d in Every(14, new DateOnly(2025, 1, 5)))
    Add(MainAccount, d, "Demo Motor Finance repayment", -365.00m, "DIRECT DEBIT", carFinance, lending);

foreach (var d in Monthly(15)) Add(MainAccount, d, "Tui Life Insurance", -164.25m, "DIRECT DEBIT", M("Tui Life"), insurance);
foreach (var d in Monthly(3)) Add(MainAccount, d, "Harbour Motor Insurance", -85.00m, "DIRECT DEBIT", M("Harbour Motor Insurance"), insurance);
foreach (var d in Monthly(28)) Add(MainAccount, d, "Rimu Health Cover", -125.00m, "DIRECT DEBIT", M("Rimu Health Cover"), insurance);

decimal[] power = [210m, 195m, 220m, 260m, 320m, 380m, 410m, 395m, 340m];
foreach (var d in Monthly(22)) Add(MainAccount, d, "Demo Electric", -power[d.Month - 1], "DIRECT DEBIT", M("Demo Electric"), utilities);

foreach (var d in Monthly(1).Concat(Monthly(15))) Add(MainAccount, d, "Demo Council Rates", -105.00m, "DIRECT DEBIT", M("Demo Council"), utilities);
foreach (var d in Monthly(10)) Add(MainAccount, d, "Demo Water Services", -40.00m, "DIRECT DEBIT", M("Demo Water"), utilities);

// Telco: August's bill drifts into 1 September, so August looks empty and September doubled.
foreach (var d in Monthly(12, toMonth: 7)) Add(MainAccount, d, "Demo Mobile and Broadband", -145.00m, "DIRECT DEBIT", M("Demo Telecom"), telco);
Add(MainAccount, new DateOnly(2025, 9, 1), "Demo Mobile and Broadband", -145.00m, "DIRECT DEBIT", M("Demo Telecom"), telco);
Add(MainAccount, new DateOnly(2025, 9, 12), "Demo Mobile and Broadband", -145.00m, "DIRECT DEBIT", M("Demo Telecom"), telco);

foreach (var d in Monthly(31))
{
    Add(MainAccount, d, "Monthly Account Fee", -12.50m, "BANK FEE", null, bankFees);
    decimal interest = d.Month switch { 6 => 2.10m, 7 => 4.46m, 8 => 15.36m, _ => 0m };
    if (interest > 0) Add(MainAccount, d, "Debit Interest", -interest, "INTEREST", null, bankFees);
}

// ---- MAIN ACCOUNT: committed by choice -------------------------------------------------

foreach (var d in Every(7, new DateOnly(2025, 1, 7))) Add(MainAccount, d, "Demo Community Fund Donation", -145.00m, "STANDING ORDER");
foreach (var d in Every(14, new DateOnly(2025, 1, 8))) Add(MainAccount, d, "Demo Home Cleaning", -125.00m, "PAYMENT");
foreach (var d in Every(14, new DateOnly(2025, 1, 6))) Add(MainAccount, d, "Demo Recreation Centre Membership", -34.00m, "DIRECT DEBIT", M("Demo Recreation Centre"), fitness);

// ---- MAIN ACCOUNT: savings, one-offs, traps --------------------------------------------

foreach (var d in Monthly(21, toMonth: 8)) Add(MainAccount, d, "Transfer to Demo Savings", -1000.00m, "TRANSFER");
foreach (var m in new[] { 6, 7, 8 }) Add(MainAccount, new DateOnly(2025, m, 18), "Transfer from Demo Savings", 2000.00m, "TRANSFER");

Add(MainAccount, new DateOnly(2025, 3, 3), "Shared Trip Reimbursement", -20.00m, "PAYMENT");
Add(MainAccount, new DateOnly(2025, 7, 14), "Demo Patio Supplies", -1145.00m, "PAYMENT", M("Demo Patio Supplies"), homeImprovement);
Add(MainAccount, new DateOnly(2025, 9, 8), "Demo Tax Services", -320.00m, "PAYMENT", M("Demo Tax Services"), null);

// ---- VISA ACCOUNT: variable spend ------------------------------------------------------

var freshMarket = M("Demo Fresh Market", "https://fresh-market.example.test");
var valueGrocer = M("Demo Value Grocer", "https://value-grocer.example.test");
var week = 0;
foreach (var d in Every(7, new DateOnly(2025, 1, 3)))
{
    var big = week++ % 2 == 0 ? freshMarket : valueGrocer;
    Add(VisaAccount, d, big.Name + " Auckland", -Between(160m, 260m), "CREDIT CARD", big, groceries, CardTime());
    var topUp = d.AddDays(3);
    if (topUp <= last) Add(VisaAccount, topUp, "Demo Fresh Market Express", -Between(28m, 60m), "CREDIT CARD", freshMarket, groceries, CardTime());
}

var z = M("Demo Fuel", "https://fuel.example.test");
foreach (var d in Every(14, new DateOnly(2025, 1, 4))) Add(VisaAccount, d, "Demo Fuel Station", -Between(85m, 110m), "CREDIT CARD", z, fuel, CardTime());

Merchant[] cafes = [M("Demo Corner Cafe"), M("Demo Burger House"), M("Demo Pizza Kitchen"), M("Demo Pizzeria")];
var uber = M("Uber", "https://www.uber.com");
var cityParking = M("Demo City Parking");
foreach (var d in Every(1, first))
{
    if (rng.NextDouble() < 0.35)
    {
        var cafe = cafes[rng.Next(cafes.Length)];
        Add(VisaAccount, d, cafe.Name + " Auckland", -Between(12m, 45m), "CREDIT CARD", cafe, eatingOut, CardTime());
    }
    if (rng.NextDouble() < 0.18) Add(VisaAccount, d, "Demo City Parking", -Between(8m, 15m), "CREDIT CARD", cityParking, parking, CardTime());
}
foreach (var d in Monthly(6).Concat(Monthly(23))) Add(VisaAccount, d, "Uber Eats", -Between(35m, 60m), "CREDIT CARD", uber, eatingOut, CardTime());

foreach (var d in Monthly(9)) Add(VisaAccount, d, "Demo Coffee Capsules", -33.01m, "CREDIT CARD", M("Demo Coffee Capsules"), groceries, CardTime());
foreach (var d in Monthly(17)) Add(VisaAccount, d, "Demo Neighbourhood Pharmacy", -Between(18m, 42m), "CREDIT CARD", M("Demo Neighbourhood Pharmacy"), pharmacy, CardTime());
foreach (var m in new[] { 2, 4, 5, 7, 8 }) Add(VisaAccount, new DateOnly(2025, m, 13), "Demo Hardware Store", -Between(45m, 120m), "CREDIT CARD", M("Demo Hardware Store"), homeImprovement, CardTime());

// ---- VISA ACCOUNT: subscriptions (Demo Film Club is deliberately duplicated from April) -----------

var filmClub = M("Demo Film Club", "https://film-club.example.test");
foreach (var d in Monthly(4, toMonth: 8)) Add(VisaAccount, d, "Demo Film Club", -19.50m, "CREDIT CARD", filmClub, streaming);
foreach (var d in Monthly(19, fromMonth: 4, toMonth: 8)) Add(VisaAccount, d, "Demo Film Club", -19.50m, "CREDIT CARD", filmClub, streaming);
foreach (var d in Monthly(11, toMonth: 8).Where(d => d.Month != 6)) Add(VisaAccount, d, "Demo Stream Plus", -21.75m, "CREDIT CARD", M("Demo Stream Plus"), streaming);
foreach (var d in Monthly(2, toMonth: 8)) Add(VisaAccount, d, "Demo Video Plus", -15.99m, "CREDIT CARD", M("Demo Video Plus"), streaming);
foreach (var d in Monthly(25, toMonth: 5)) Add(VisaAccount, d, "Demo Audiobook Club", -12.25m, "CREDIT CARD", M("Demo Audiobook Club"), streaming);
foreach (var m in new[] { 2, 8 }) Add(VisaAccount, new DateOnly(2025, m, 20), "Demo Home Monitor Plan", -52.00m, "CREDIT CARD", M("Demo Home Monitor"), streaming);
Add(VisaAccount, new DateOnly(2025, 2, 14), "Annual Card Fee", -75.00m, "BANK FEE", null, bankFees);

// ---- VISA ACCOUNT: Afterpay (April 320.50 vs May 92.40 is asserted by the tests) --------

var afterpay = M("Afterpay", "https://www.afterpay.com/en-NZ");
(int Month, int Day, decimal Amount)[] afterpayRows =
[
    (4, 3, 150.00m), (4, 17, 120.50m), (4, 30, 50.00m),
    (5, 14, 92.40m),
    (7, 3, 167.95m), (7, 17, 141.71m), (7, 31, 95.08m),
    (8, 14, 60.00m), (8, 28, 60.00m),
    (9, 11, 60.00m),
];
foreach (var (month, day, amount) in afterpayRows)
    Add(VisaAccount, new DateOnly(2025, month, day), "Afterpay repayment", -amount, "CREDIT CARD", afterpay, lending, CardTime());

// ---- VISA ACCOUNT: healthcare provider switch ---------------

var telehealth = M("Demo Telehealth", "https://telehealth.example.test");
var clinic = M("Demo Family Clinic");
var communityPharmacy = M("Demo Community Pharmacy", "https://pharmacy.example.test");
foreach (var d in Monthly(7, toMonth: 7)) Add(VisaAccount, d, "Demo Telehealth Visit", -90.00m, "CREDIT CARD", telehealth, healthcare, CardTime());
Add(VisaAccount, new DateOnly(2025, 8, 7), "Demo Telehealth Visit", -95.00m, "CREDIT CARD", telehealth, healthcare, CardTime());
Add(VisaAccount, new DateOnly(2025, 7, 21), "Demo Family Clinic", -42.00m, "CREDIT CARD", clinic, healthcare, CardTime());
foreach (var day in new[] { 5, 12, 26 }) Add(VisaAccount, new DateOnly(2025, 8, day), "Demo Family Clinic", -45.00m, "CREDIT CARD", clinic, healthcare, CardTime());
Add(VisaAccount, new DateOnly(2025, 7, 22), "Demo Community Pharmacy", -24.85m, "CREDIT CARD", communityPharmacy, pharmacy, CardTime());
Add(VisaAccount, new DateOnly(2025, 8, 28), "Demo Community Pharmacy", -68.10m, "CREDIT CARD", communityPharmacy, pharmacy, CardTime());

// ---- VISA ACCOUNT: one-offs, reimbursables, un-enriched rows ----------------------------

Add(VisaAccount, new DateOnly(2025, 3, 14), "Demo Repair Shop", -95.00m, "CREDIT CARD", null, null, CardTime());
foreach (var d in new[] { new DateOnly(2025, 6, 9), new DateOnly(2025, 6, 23), new DateOnly(2025, 7, 7), new DateOnly(2025, 7, 28) })
    Add(VisaAccount, d, "Demo Physical Therapy", -75.00m, "CREDIT CARD", M("Demo Physical Therapy"), healthcare, CardTime());
Add(VisaAccount, new DateOnly(2025, 7, 10), "Demo Online Market", -98.99m, "CREDIT CARD", M("Demo Online Market"), retail, CardTime());
Add(VisaAccount, new DateOnly(2025, 7, 20), "Demo Outdoor Store", -99.00m, "CREDIT CARD", M("Demo Outdoor Store"), retail, CardTime());
Add(VisaAccount, new DateOnly(2025, 9, 3), "Demo Regional Air", -425.80m, "CREDIT CARD", M("Demo Regional Air", "https://regional-air.example.test"), airTravel, CardTime());
Add(VisaAccount, new DateOnly(2025, 9, 5), "Demo Tech Conference", -168.40m, "CREDIT CARD", null, null, CardTime());

// ---- Visa payoff: main -> visa on the 21st for the previous cycle's card spend ----------

foreach (var payday in Monthly(21, toMonth: 8))
{
    var cycleStart = payday.AddMonths(-1);
    var cycleSpend = rows
        .Where(r => r.Account == VisaAccount && r.Amount < 0)
        .Where(r => LocalDate(r.Date) >= cycleStart && LocalDate(r.Date) < payday)
        .Sum(r => -r.Amount);
    if (cycleSpend <= 0) continue;
    Add(MainAccount, payday, "Transfer to Demo Visa", -cycleSpend, "TRANSFER");
    Add(VisaAccount, payday, "Payment Received Thank You", cycleSpend, "PAYMENT");
}

// ---- Running balance on the main account only (Akahu omits it on the card) -------------

var balance = 1500.00m;
foreach (var row in rows.Where(r => r.Account == MainAccount).OrderBy(r => r.Date).ThenBy(r => r.Id))
{
    balance = decimal.Round(balance + row.Amount, 2);
    row.Balance = balance;
}

// ---- Write -----------------------------------------------------------------------------

var ordered = rows.OrderByDescending(r => r.Date).ThenBy(r => r.Id).ToList();
var json = JsonSerializer.Serialize(ordered, new JsonSerializerOptions
{
    WriteIndented = true,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
});
File.WriteAllText(outputPath, json + "\n", new UTF8Encoding(false));

Console.WriteLine($"Wrote {ordered.Count} transactions to {outputPath}");
Console.WriteLine($"  main account rows: {ordered.Count(r => r.Account == MainAccount)}");
Console.WriteLine($"  visa account rows: {ordered.Count(r => r.Account == VisaAccount)}");
Console.WriteLine($"  local date range:  {LocalDate(ordered[^1].Date)} to {LocalDate(ordered[0].Date)}");

DateOnly LocalDate(DateTime utc) => DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(utc, nz));

static string Md5(string value) => Convert.ToHexStringLower(MD5.HashData(Encoding.UTF8.GetBytes(value)));

static string Slug(string value) => new string(value.ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray());

// ---- Akahu wire shape ------------------------------------------------------------------

sealed class Row
{
    [JsonPropertyName("_id")] public required string Id { get; init; }
    [JsonPropertyName("_account")] public required string Account { get; init; }
    [JsonPropertyName("_user")] public required string User { get; init; }
    [JsonPropertyName("_connection")] public required string Connection { get; init; }
    [JsonPropertyName("created_at")] public required DateTime CreatedAt { get; init; }
    [JsonPropertyName("updated_at")] public required DateTime UpdatedAt { get; init; }
    [JsonPropertyName("date")] public required DateTime Date { get; init; }
    [JsonPropertyName("description")] public required string Description { get; init; }
    [JsonPropertyName("amount")] public required decimal Amount { get; init; }
    [JsonPropertyName("balance")] public decimal? Balance { get; set; }
    [JsonPropertyName("type")] public required string Type { get; init; }
    [JsonPropertyName("hash")] public required string Hash { get; init; }
    [JsonPropertyName("meta")] public required Meta Meta { get; init; }
    [JsonPropertyName("merchant")] public Merchant? Merchant { get; init; }
    [JsonPropertyName("category")] public Category? Category { get; init; }
}

sealed record Meta(
    [property: JsonPropertyName("card_suffix")] string? CardSuffix,
    [property: JsonPropertyName("logo")] string? Logo);

sealed record Merchant(
    [property: JsonPropertyName("_id")] string Id,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("website")] string? Website,
    [property: JsonPropertyName("nzbn")] string? Nzbn);

sealed record Category(
    [property: JsonPropertyName("_id")] string Id,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("groups")] Groups Groups);

sealed record Groups([property: JsonPropertyName("personal_finance")] Group PersonalFinance);

sealed record Group(
    [property: JsonPropertyName("_id")] string Id,
    [property: JsonPropertyName("name")] string Name);
