using System.Data;
using System.Net;
using RecDiffy.Extensions;

namespace RecDiffy.PublicDataDemo;

/// <summary>One tab of the page: its id, its label and its HTML.</summary>
internal sealed record Tab(string Id, string Label, string Title, string Html);
