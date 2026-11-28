using ChatSimproAI.Application.Chat;

namespace ChatSimproAI.Tests;

public class DatabaseQuestionRouterTests
{
    [Theory]
    [InlineData("Resume los documentos que cargué")]
    [InlineData("Hazme un resumen de los PDF de la carpeta")]
    [InlineData("¿Qué explica el manual sobre la calibración?")]
    [InlineData("Resume el informe y sus conclusiones")]
    [InlineData("¿Qué contiene el archivo adjunto?")]
    public void DocumentQuestionsDoNotInvokeDatabase(string question)
    {
        Assert.False(DatabaseQuestionRouter.IsDatabaseQuestion(question));
    }

    [Theory]
    [InlineData("¿Cuántos registros hay en la base de datos?")]
    [InlineData("Consulta la BD y dime cuántos usuarios están registrados")]
    [InlineData("Busca los datos almacenados en la base de datos")]
    [InlineData("Dame el total de registros SQL")]
    public void ExplicitDatabaseQuestionsInvokeDatabase(string question)
    {
        Assert.True(DatabaseQuestionRouter.IsDatabaseQuestion(question));
    }

    [Theory]
    [InlineData("Muéstrame la estructura de la base de datos")]
    [InlineData("¿Qué tablas tiene la BD?")]
    [InlineData("Dime las columnas de la tabla usuarios")]
    public void SchemaRequestsAreRecognizedForBlocking(string question)
    {
        Assert.True(DatabaseQuestionRouter.IsSchemaQuestion(question));
    }

    [Theory]
    [InlineData("Resume la tabla de contenido del documento")]
    [InlineData("Busca la palabra tabla en el PDF")]
    public void DocumentReferencesToTablesDoNotTriggerDatabase(string question)
    {
        Assert.False(DatabaseQuestionRouter.IsDatabaseQuestion(question));
    }
}
