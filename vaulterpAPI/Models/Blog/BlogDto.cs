namespace vaulterpAPI.Models.Blog
{
    //public class BlogDto
    //{
    //    public Guid? Id { get; set; }

    //    public string Title { get; set; }
    //    public string Slug { get; set; }

    //    public string? Content { get; set; }

    //    public Guid? AuthorId { get; set; }
    //    public string AuthorName { get; set; }

    //    public string FeaturedImage { get; set; }
    //    public string[] Tags { get; set; }

    //    public string Status { get; set; }

    //    public int Views { get; set; }
    //    public int Likes { get; set; }
    //    public IFormFile Image { get; set; }
    //}

    public class BlogDto
    {
        public Guid? Id { get; set; }

        public string Title { get; set; }
        public string Slug { get; set; }

        // OLD FLOW (Simple Blog)
        public string? Content { get; set; }

        // NEW FLOW (Structured Blog JSON)
        public string? SectionsJson { get; set; }

        public Guid? AuthorId { get; set; }
        public string AuthorName { get; set; }

        public string FeaturedImage { get; set; }
        public string[] Tags { get; set; }

        public string Status { get; set; }

        public int Views { get; set; }
        public int Likes { get; set; }

        public IFormFile Image { get; set; }
    }


}
