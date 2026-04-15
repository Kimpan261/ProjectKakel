using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProjectKakel.Data;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace ProjectKakel.Controllers.Api
{
    [Authorize(Roles = "Manager,Admin")]
    [Route("api/[controller]")]
    [ApiController]
    public class ManagerApiController : ControllerBase
    {
        private readonly ApplicationDbContext _context;

        public ManagerApiController(ApplicationDbContext context)
        {
            _context = context;
        }

        [HttpGet("TradePerformance")]
        public async Task<IActionResult> GetTradePerformance([FromQuery] string timeframe = "monthly")
        {
            var trades = await _context.NexoTrades
                .Where(t => t.Type == "REALIZED_PNL" || t.Type == "FUNDING_FEE")
                .OrderBy(t => t.Timestamp)
                .ToListAsync();

            if (!trades.Any())
                return Ok(new { labels = new string[0], values = new decimal[0] });

            var grouped = trades.GroupBy(t => 
            {
                if (timeframe == "daily") return t.Timestamp.ToString("yyyy-MM-dd");
                if (timeframe == "weekly") {
                    var cal = System.Globalization.DateTimeFormatInfo.CurrentInfo.Calendar;
                    int week = cal.GetWeekOfYear(t.Timestamp.DateTime, System.Globalization.CalendarWeekRule.FirstDay, DayOfWeek.Monday);
                    return $"{t.Timestamp.Year}-W{week:D2}";
                }
                if (timeframe == "yearly") return t.Timestamp.ToString("yyyy");
                
                // default monthly
                return t.Timestamp.ToString("yyyy-MM");
            }).ToList();

            var labels = grouped.Select(g => g.Key).ToList();
            var values = new System.Collections.Generic.List<decimal>();

            decimal cumulative = 0;
            foreach(var g in grouped)
            {
                var rowTotal = g.Sum(x => x.Amount);
                cumulative += rowTotal;
                values.Add(cumulative);
            }

            return Ok(new { labels, values });
        }
    }
}
