namespace QueryMind.Commerce;

public static class AnalysisTemplates
{
    public static readonly string[] Queries = [
        "SELECT sum(net) AS revenue FROM commerce.sales",
        "SELECT to_char(ordered_on,'YYYY-MM') AS month, sum(net) AS revenue, count(*) AS orders FROM commerce.sales GROUP BY 1 ORDER BY 1",
        "SELECT c.city, sum(s.net) AS revenue FROM commerce.sales s JOIN commerce.customers c ON c.id=s.customer_id GROUP BY c.city ORDER BY revenue DESC",
        "SELECT sum(gross) AS gross_revenue FROM commerce.sales",
        "SELECT round(avg(net),2) AS average_order_value FROM commerce.sales",
        "SELECT round(100.0*count(*) FILTER (WHERE refunds>0)/nullif(count(*),0),2) AS returned_percent FROM commerce.sales",
        "SELECT c.name,sum(s.net) AS spending FROM commerce.sales s JOIN commerce.customers c ON c.id=s.customer_id GROUP BY c.id,c.name ORDER BY spending DESC,c.id LIMIT 10",
        "SELECT count(*) AS customers FROM (SELECT customer_id FROM commerce.sales GROUP BY customer_id HAVING count(*)>1) AS repeat_buyers",
        "SELECT name,stock FROM commerce.products WHERE stock<10 ORDER BY stock,id",
        "SELECT p.name,sum(i.quantity) AS units FROM commerce.order_items i JOIN commerce.products p ON p.id=i.product_id JOIN commerce.orders o ON o.id=i.order_id WHERE o.status='completed' GROUP BY p.id,p.name ORDER BY units DESC,p.id LIMIT 5",
        "SELECT to_char(ordered_on,'YYYY-MM') AS month,count(DISTINCT customer_id) AS customers FROM commerce.sales GROUP BY 1 ORDER BY 1",
        "SELECT method,sum(amount) AS collected FROM commerce.payments GROUP BY method ORDER BY collected DESC",
        "SELECT extract(quarter FROM ordered_on)::int AS quarter,sum(net) AS revenue FROM commerce.sales GROUP BY 1 ORDER BY 1",
        "SELECT to_char(ordered_on,'YYYY-MM') AS month,sum(refunds) AS refunded FROM commerce.sales GROUP BY 1 ORDER BY 1",
        "SELECT count(*) AS cancelled FROM commerce.orders WHERE status='cancelled'",
        "SELECT c.name,count(p.id) AS products FROM commerce.categories c LEFT JOIN commerce.products p ON p.category_id=c.id GROUP BY c.id,c.name ORDER BY products DESC,c.id",
        "SELECT s.name,sum(p.stock) AS stock FROM commerce.suppliers s JOIN commerce.products p ON p.supplier_id=s.id GROUP BY s.id,s.name ORDER BY stock DESC,s.id",
        "SELECT id, ordered_on, customer_id, net FROM commerce.sales ORDER BY id DESC LIMIT 8"
    ];
}
