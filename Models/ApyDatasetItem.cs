using System;

namespace NSDL_Protean_DNF.Models
{

    public class ApyDatasetItem
    {
        public long ImportId { get; set; }

        public string Description { get; set; }

        public DateTime TimeStamp { get; set; }

        public int FilesImported { get; set; }

        public bool IsSelected { get; set; }
    }
}