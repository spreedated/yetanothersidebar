using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Services.Models
{
    public sealed record EolResponse
    {
        private readonly List<EolProduct> _products = [];

        [JsonIgnore()]
        public EolProduct[] Products
        {
            get
            {
                return [.. _products];
            }
        }

        [JsonIgnore()]
        public DateTime DateRetrieved { get; init; }

        internal void AddProduct(EolProduct product)
        {
            _products.Add(product);
        }

        internal void RemoveProduct(EolProduct product)
        {
            _products.Remove(product);
        }
    }
}
