using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using System.Data.Entity.Validation;
using System.Text;

namespace BashkircevObuv
{
    public partial class AddEditPage : Page
    {
        private Products currentProduct = null;
        private string selectedPhotoPath = "";

        private List<SizeRow> selectedSizes = new List<SizeRow>();

        public AddEditPage()
        {
            InitializeComponent();

            if (!CurrentUserClass.IsAdmin && !CurrentUserClass.IsManager)
            {
                MessageBox.Show("У вас нет прав для добавления обуви.");
                Manager.MainFrame.Navigate(new ProductPage());
                return;
            }

            var context = BashkircevObuvEntities.GetContext();

            CategoryBox.ItemsSource = context.Category.ToList();
            SubCategoryBox.ItemsSource = context.Set<SubCategory>().ToList();
            ManufacturerBox.ItemsSource = context.Manufacturers.ToList();
            SizeBox.ItemsSource = context.Sizes.ToList();
        }

        public AddEditPage(Products product) : this()
        {
            currentProduct = product;

            NameBox.Text = product.ProductName;

            CategoryBox.SelectedValue = product.CategoryID;
            SubCategoryBox.SelectedValue = product.SubCategoryID;
            ManufacturerBox.SelectedValue = product.ManufacturerID;

            PriceBox.Text = product.ProductCost.ToString();

            DescriptionBox.Text = product.ProductDescription;
            CompositionBox.Text = product.ProductComposititon;

            if (!string.IsNullOrEmpty(product.ProductPhoto))
            {
                PhotoBox.Text = product.ProductPhoto;
            }

            var context = BashkircevObuvEntities.GetContext();

            var stockItems = context.StockItems
                .Where(s => s.ProductID == product.ProductID)
                .ToList();

            foreach (var stock in stockItems)
            {
                int quantity = 0;
                int.TryParse(stock.QuantityAvailable, out quantity);

                var size = context.Sizes
                    .FirstOrDefault(s => s.SizeID == stock.SizeID);

                if (size != null)
                {
                    selectedSizes.Add(new SizeRow
                    {
                        SizeID = size.SizeID,
                        SizeValue = size.SizeValue,
                        Quantity = quantity
                    });
                }
            }

            SizesListView.ItemsSource = selectedSizes;

            Title = "Редактирование обуви";
        }

        private void ChoosePhotoButton_Click(object sender, RoutedEventArgs e)
        {
            OpenFileDialog dialog = new OpenFileDialog();

            dialog.Filter = "Изображения|*.png;*.jpg;*.jpeg;*.bmp";

            if (dialog.ShowDialog() == true)
            {
                selectedPhotoPath = dialog.FileName;
                PhotoBox.Text = Path.GetFileName(selectedPhotoPath);
            }
        }

        private void AddSizeButton_Click(object sender, RoutedEventArgs e)
        {
            ErrorText.Text = "";

            if (SizeBox.SelectedItem == null)
            {
                ErrorText.Text = "Выберите размер.";
                return;
            }

            int quantity;

            if (!int.TryParse(QuantityBox.Text, out quantity) || quantity <= 0)
            {
                ErrorText.Text = "Введите правильное количество пар.";
                return;
            }

            var selectedSize = (Sizes)SizeBox.SelectedItem;

            if (selectedSizes.Any(s => s.SizeID == selectedSize.SizeID))
            {
                ErrorText.Text = "Этот размер уже добавлен.";
                return;
            }

            selectedSizes.Add(new SizeRow
            {
                SizeID = selectedSize.SizeID,
                SizeValue = selectedSize.SizeValue,
                Quantity = quantity
            });

            SizesListView.ItemsSource = null;
            SizesListView.ItemsSource = selectedSizes;

            QuantityBox.Clear();
            SizeBox.SelectedItem = null;
        }

        private void SaveButton_Click(object sender, RoutedEventArgs e)
        {
            ErrorText.Text = "";

            if (!CurrentUserClass.IsAdmin && !CurrentUserClass.IsManager)
            {
                MessageBox.Show("Недостаточно прав.");
                return;
            }

            if (string.IsNullOrWhiteSpace(NameBox.Text))
            {
                ErrorText.Text = "Введите название обуви.";
                return;
            }

            if (CategoryBox.SelectedValue == null ||
                SubCategoryBox.SelectedValue == null ||
                ManufacturerBox.SelectedValue == null)
            {
                ErrorText.Text = "Выберите категорию, подкатегорию и производителя.";
                return;
            }

            decimal price;

            if (!decimal.TryParse(PriceBox.Text.Replace(',', '.'),
                NumberStyles.Any, CultureInfo.InvariantCulture, out price) || price <= 0)
            {
                ErrorText.Text = "Введите правильную цену.";
                return;
            }

            if (selectedSizes.Count == 0)
            {
                ErrorText.Text = "я бы один размер обуви.";
                return;
            }

            try
            {
                var context = BashkircevObuvEntities.GetContext();

                string photoFileName = currentProduct?.ProductPhoto;

                if (!string.IsNullOrWhiteSpace(selectedPhotoPath))
                {
                    string photoFolder = Path.Combine(
                        AppDomain.CurrentDomain.BaseDirectory, "Products");

                    Directory.CreateDirectory(photoFolder);

                    photoFileName = Guid.NewGuid().ToString("N") +
                                    Path.GetExtension(selectedPhotoPath);

                    string destination = Path.Combine(photoFolder, photoFileName);

                    File.Copy(selectedPhotoPath, destination, true);
                }

                Products product;

                if (currentProduct == null)
                {
                    product = new Products();
                    context.Products.Add(product);
                }
                else
                {
                    product = currentProduct;
                }

                product.ProductName = NameBox.Text.Trim();
                product.CategoryID = (int)CategoryBox.SelectedValue;
                product.SubCategoryID = (int)SubCategoryBox.SelectedValue;
                product.ManufacturerID = (int)ManufacturerBox.SelectedValue;
                product.ProductCost = price;
                product.ProductDescription = DescriptionBox.Text.Trim();
                product.ProductComposititon = CompositionBox.Text.Trim();

                product.ProductPhoto = photoFileName;

                context.SaveChanges();

                foreach (var size in selectedSizes)
                {
                    var stockItem = context.StockItems.FirstOrDefault(s =>
                        s.ProductID == product.ProductID &&
                        s.SizeID == size.SizeID);

                    if (stockItem == null)
                    {
                        stockItem = new StockItems
                        {
                            ProductID = product.ProductID,
                            SizeID = size.SizeID
                        };

                        context.StockItems.Add(stockItem);
                    }

                    stockItem.QuantityAvailable = size.Quantity.ToString();
                }

                context.SaveChanges();

                MessageBox.Show("Обувь успешно добавлена!");

                Manager.MainFrame.Navigate(new ProductPage());
            }
            catch (DbEntityValidationException ex)
            {
                StringBuilder errors = new StringBuilder();

                foreach (var entityError in ex.EntityValidationErrors)
                {
                    errors.AppendLine("Таблица: " +
                        entityError.Entry.Entity.GetType().Name);

                    foreach (var error in entityError.ValidationErrors)
                    {
                        errors.AppendLine(
                            "Поле: " + error.PropertyName +
                            " — " + error.ErrorMessage);
                    }
                }

                MessageBox.Show(errors.ToString(),
                    "Ошибки проверки данных",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Не удалось добавить обувь: " + ex.Message);
            }
        }

        private void BackButton_Click(object sender, RoutedEventArgs e)
        {
            Manager.MainFrame.Navigate(new ProductPage());
        }

        private class SizeRow
        {
            public int SizeID { get; set; }
            public string SizeValue { get; set; }
            public int Quantity { get; set; }
        }
    }
}