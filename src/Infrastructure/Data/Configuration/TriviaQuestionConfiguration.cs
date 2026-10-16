using Domain.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Data.Configuration;

internal sealed class TriviaQuestionConfiguration : IEntityTypeConfiguration<TriviaQuestion>
{
    public void Configure(EntityTypeBuilder<TriviaQuestion> builder)
    {
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Text).HasMaxLength(TriviaQuestion.TextMaxLength).IsRequired();
        builder.Property(x => x.CorrectAnswer).HasMaxLength(TriviaQuestion.AnswerMaxLength).IsRequired();
        builder.Property(x => x.WrongAnswer1).HasMaxLength(TriviaQuestion.AnswerMaxLength).IsRequired();
        builder.Property(x => x.WrongAnswer2).HasMaxLength(TriviaQuestion.AnswerMaxLength).IsRequired();
        builder.Property(x => x.WrongAnswer3).HasMaxLength(TriviaQuestion.AnswerMaxLength).IsRequired();
        builder.Property(x => x.Order).HasDefaultValue(0);

        builder.Ignore(x => x.WrongAnswers);

        builder.HasOne(x => x.Section)
            .WithMany(x => x.TriviaQuestions)
            .HasForeignKey(x => x.SectionId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
