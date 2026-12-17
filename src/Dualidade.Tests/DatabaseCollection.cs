namespace Dualidade.Tests;

// Os testes de falha injetam constraints temporárias no mesmo schema descartável.
[CollectionDefinition("PostgreSQL", DisableParallelization = true)]
public sealed class DatabaseCollection;
