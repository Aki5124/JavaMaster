using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using JavaMaster.Api.Data;
using JavaMaster.Api.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace JavaMaster.Api.Tests.Integration;

public class QuizzesApiTests
{
    [Fact]
    public async Task Student_CannotUseTheTeacherQuizApi()
    {
        using var factory = new ApiFactory();
        await factory.SeedAsync();
        using var client = await factory.CreateSignedInClientAsync();

        var list = await client.GetAsync("/api/quizzes");
        Assert.Equal(HttpStatusCode.Forbidden, list.StatusCode);

        var create = await client.PostAsJsonAsync("/api/quizzes", new
        {
            name = "Should not save",
            share = "public",
            cover = 1,
            cards = new[] { Card() }
        });
        Assert.Equal(HttpStatusCode.Forbidden, create.StatusCode);
    }

    [Fact]
    public async Task Teacher_CanCreateAndReadBackAQuiz()
    {
        using var factory = new ApiFactory();
        await factory.SeedAsync();
        await PromoteAsync(factory);
        using var client = await factory.CreateSignedInClientAsync();

        var create = await client.PostAsJsonAsync("/api/quizzes", new
        {
            name = "Variables check",
            share = "public",
            cover = 2,
            cards = new[] { Card() }
        });
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);

        var created = await create.Content.ReadFromJsonAsync<JsonElement>();
        var id = created.GetProperty("id").GetInt32();
        Assert.Equal("Variables check", created.GetProperty("name").GetString());
        Assert.Equal(1, created.GetProperty("items").GetInt32());
        Assert.Equal(6, created.GetProperty("code").GetString()!.Length);

        var read = await client.GetFromJsonAsync<JsonElement>("/api/quizzes/" + id);
        Assert.Equal("Variables check", read.GetProperty("name").GetString());
        Assert.Equal(1, read.GetProperty("cards").GetArrayLength());

        var list = await client.GetFromJsonAsync<JsonElement>("/api/quizzes");
        Assert.Equal(1, list.GetArrayLength());
    }

    private static object Card() => new
    {
        type = "multiple-choice",
        question = "Which type holds a whole number?",
        options = new[] { "int", "double", "String", "boolean" },
        correct = 0,
        timer = 30
    };

    private static async Task PromoteAsync(ApiFactory factory)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var user = await db.Users.SingleAsync(u => u.Username == ApiFactory.TestUsername);
        user.Role = UserRole.Professor;
        await db.SaveChangesAsync();
    }
}
