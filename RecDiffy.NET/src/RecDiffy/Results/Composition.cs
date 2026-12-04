using System.Collections.Immutable;
using RecDiffy.Rules;

namespace RecDiffy.Results;

[Flags]
public enum Composition
{
    None = 0,
    OneToOne = 1,
    ManyToOne = 2,
    OneToMany = 4,
    Package = 8,
    LifecycleCollapsed = 16,
}
