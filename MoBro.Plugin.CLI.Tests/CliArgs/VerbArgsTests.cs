using System.Reflection;
using CommandLine;
using MoBro.Plugin.Cli.CliArgs;
using Xunit;

namespace MoBro.Plugin.CLI.Tests.CliArgs;

public class VerbArgsTests
{
  // WithParsed<T> in Program.cs also runs for subclasses of T, so a verb deriving from another one would run both actions
  [Fact]
  public void Verbs_ShouldNotDeriveFromOtherVerbs()
  {
    var verbs = typeof(PublishArgs).Assembly.GetTypes()
      .Where(type => type.GetCustomAttribute<VerbAttribute>(inherit: false) != null)
      .ToArray();

    Assert.NotEmpty(verbs);
    Assert.DoesNotContain(verbs, verb => verbs.Any(other => other != verb && other.IsAssignableFrom(verb)));
  }
}
