namespace TestInfrastructure.Docker;

public sealed class DockerFactAttribute : Xunit.FactAttribute
{
    public DockerFactAttribute()
    {
        if (!DockerProbe.IsAvailable)
            Skip = DockerProbe.SkipReason;
    }
}

public sealed class DockerTheoryAttribute : Xunit.TheoryAttribute
{
    public DockerTheoryAttribute()
    {
        if (!DockerProbe.IsAvailable)
            Skip = DockerProbe.SkipReason;
    }
}
