using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Api.Features.Comments;

public class CommentConfiguration : IEntityTypeConfiguration<Comment>
{
  public void Configure(EntityTypeBuilder<Comment> builder)
  {
    builder.ToTable("Comments");

    builder.HasKey(c => c.Id);

    builder.Property(c => c.Id)
      .HasColumnName("Id")
      .IsRequired();

    builder.Property(c => c.CreatedDate)
      .HasColumnName("CreatedDate")
      .IsRequired();

    builder.Property(c => c.UpdatedDate)
      .HasColumnName("UpdatedDate")
      .IsRequired(false);

    builder.Property(c => c.Content)
      .HasMaxLength(1000)
      .IsRequired();

    builder.Property(c => c.LikeCount)
      .HasDefaultValue(0)
      .IsRequired();

    builder.Property(c => c.DislikeCount)
      .HasDefaultValue(0)
      .IsRequired();

    builder.HasOne(c => c.User)
      .WithMany(u => u.Comments)
      .HasForeignKey(c => c.UserId)
      .OnDelete(DeleteBehavior.Restrict);

    builder.HasOne(c => c.Post)
      .WithMany(p => p.Comments)
      .HasForeignKey(c => c.PostId)
      .OnDelete(DeleteBehavior.Cascade);

    builder.HasOne(c => c.Player)
      .WithMany(p => p.Comments)
      .HasForeignKey(c => c.PlayerId)
      .OnDelete(DeleteBehavior.Cascade);

    builder.HasOne(c => c.Squad)
      .WithMany(s => s.Comments)
      .HasForeignKey(c => c.SquadId)
      .OnDelete(DeleteBehavior.Cascade);

    builder.HasOne(c => c.ParentComment)
      .WithMany(c => c.Replies)
      .HasForeignKey(c => c.ParentCommentId)
      .OnDelete(DeleteBehavior.Restrict);

    builder.HasIndex(c => new { c.PostId, c.ParentCommentId, c.IsApproved, c.CreatedDate });
    builder.HasIndex(c => new { c.PlayerId, c.ParentCommentId, c.IsApproved, c.CreatedDate });
    builder.HasIndex(c => new { c.SquadId, c.ParentCommentId, c.IsApproved, c.CreatedDate });
  }
}