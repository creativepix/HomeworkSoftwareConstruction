using System.Text;
using System.Text.Encodings.Web;
using ApiGateway.Models;

namespace ApiGateway.Services;

public class DashboardRenderer
{
    public string Render(string assignmentId, IReadOnlyList<BuildReportDto> reports)
    {
        var encoder = HtmlEncoder.Default;
        var html = new StringBuilder();
        html.Append("""
            <!doctype html><html lang="ru"><head><meta charset="utf-8">
            <meta name="viewport" content="width=device-width,initial-scale=1">
            <title>Отчёты</title><style>
            body{font-family:Arial,sans-serif;max-width:700px;margin:30px auto;padding:0 15px;background:#f4f4f4}
            .card{background:white;border:1px solid gray;border-left:6px solid red;padding:10px 15px;margin-bottom:10px}
            .card.ok{border-left-color:green}
            .status{font-weight:bold;color:darkred}.ok .status{color:green}
            .meta{font-size:12px;color:gray;margin-top:8px}
            </style></head><body>
            """);
        html.Append("<h1>Отчёты по заданию ")
            .Append(encoder.Encode(assignmentId))
            .Append("</h1><p>Зелёный - работа принята, красный - нужна проверка.</p>");

        if (reports.Count == 0)
        {
            html.Append("<p>Сдач пока нет.</p>");
        }
        else
        {
            html.Append("<div>");
            foreach (var report in reports.OrderByDescending(item => item.CreatedAt))
            {
                html.Append(report.Success ? "<article class=\"card ok\">" : "<article class=\"card\">")
                    .Append("<b>")
                    .Append(encoder.Encode(report.StudentName))
                    .Append("</b> - <span class=\"status\">")
                    .Append(encoder.Encode(report.Status))
                    .Append("</span><p>")
                    .Append(encoder.Encode(report.Details))
                    .Append("</p><a href=\"/api/artifacts/")
                    .Append(report.ArtifactId)
                    .Append("/content\">Скачать работу</a><div class=\"meta\">Artifact: ")
                    .Append(report.ArtifactId)
                    .Append(" · ")
                    .Append(report.CreatedAt.ToString("u"))
                    .Append("</div></article>");
            }

            html.Append("</div>");
        }

        html.Append("</body></html>");
        return html.ToString();
    }
}
