using System.Diagnostics.CodeAnalysis;

namespace RecDiffy.Tests.ApiShapes;

#pragma warning disable MA0016, MA0095
public delegate TResult Turn<in TInput, out TResult>(TInput input);
